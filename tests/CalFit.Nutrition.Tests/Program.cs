using System.Net;
using System.Text;
using System.Text.Json;
using CalFit.Api.Models;
using CalFit.Api.Services;
using CalFit.Api.Data;
using CalFit.Api.DTOs;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection;

var tests = new List<(string, Func<Task>)>();
void Test(string name, Func<Task> action) => tests.Add((name, action));
void Assert(bool condition) { if (!condition) throw new Exception("Assertion failed"); }
async Task Throws<T>(Func<Task> action) where T : Exception
{ try { await action(); } catch(T) { return; } throw new Exception("Expected " + typeof(T).Name); }
string fixture = """
{"fdcId":123,"description":"Rice, cooked (fixture)","dataType":"Foundation","foodNutrients":[
{"nutrient":{"id":1008,"name":"Energy","unitName":"KCAL"},"amount":100},
{"nutrient":{"id":1003,"name":"Protein","unitName":"G"},"amount":10},
{"nutrient":{"id":1004,"name":"Fat","unitName":"G"},"amount":2},
{"nutrient":{"id":1005,"name":"Carbohydrate","unitName":"G"},"amount":15},
{"nutrient":{"id":1093,"name":"Sodium","unitName":"MG"},"amount":0},
{"nutrient":{"id":1106,"name":"Vitamin A, RAE","unitName":"UG"},"amount":5}
]}
""";
NutritionSnapshot Reference() { using var doc=JsonDocument.Parse(fixture); return UsdaFoodService.ParseReference(doc.RootElement); }
var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> { ["Usda:ApiKey"]="test-only-key",["Groq:ApiKey"]="test-only-key",["Groq:Model"]="test-model" }).Build();
var estimates = new NutritionEstimateProtector(new EphemeralDataProtectionProvider());
Test("385g scales every nutrient from per-100g references without changing units", () =>
{
    var scaled=Reference().Scale(385);
    Assert(scaled.Value(1008,"kcal")==385 && scaled.Value(1003,"g")==38.5);
    Assert(scaled.Value(1106,"µg")==19.25 && scaled.Nutrients.Single(n=>n.Id==1106).Unit=="µg");
    return Task.CompletedTask;
});
Test("missing micronutrients remain null; true zero sodium remains zero", () =>
{
    var scaled=Reference().Scale(250);
    Assert(scaled.Value(1089,"mg")==null && scaled.Value(1093,"mg")==0);
    Assert(scaled.Nutrients.Any(n=>n.Id==1178) && scaled.Nutrients.Any(n=>n.Id==1185)); return Task.CompletedTask;
});
Test("repeated weight updates recalculate from reference without cumulative drift", () =>
{
    var scaled=Reference().Scale(385).Scale(50).Scale(100);
    Assert(scaled.Value(1003,"g")==10 && Reference().WeightGrams==0);return Task.CompletedTask;
});
Test("reject invalid weight and serving-sized/branded references", async () =>
{
    foreach(double g in new[]{0,-1,double.NaN,double.PositiveInfinity,10001}) await Throws<ArgumentException>(()=>Task.FromResult(Reference().Scale(g)));
    using var doc=JsonDocument.Parse(fixture.Replace("Foundation","Branded"));
    await Throws<InvalidDataException>(()=>Task.FromResult(UsdaFoodService.ParseReference(doc.RootElement)));
});
Test("USDA transport puts API key in header, caches reference and preserves source identity", async () =>
{
    int requests=0;
    using var http=new HttpClient(new Handler(r=>
    {
        requests++; Assert(!r.RequestUri!.Query.Contains("key") && r.Headers.GetValues("X-Api-Key").Single()=="test-only-key");
        return Json(fixture);
    }));
    var service=new UsdaFoodService(http,config,new MemoryCache(new MemoryCacheOptions()));
    var a=await service.GetAsync(123,default);var b=await service.GetAsync(123,default);
    Assert(requests==1 && a.FdcId==123 && b.Description.Contains("Rice"));
});
Test("Groq estimates the measured portion without USDA and preserves unavailable values", async () =>
{
    using var groqHttp=new HttpClient(new Handler(r=>
    {
        string body=r.Content!.ReadAsStringAsync().GetAwaiter().GetResult();Assert(body.Contains("FOR THIS MEASURED PORTION"));
        return Json(JsonSerializer.Serialize(new {choices=new[]{new {message=new {content="{\"isFood\":true,\"foodName\":\"Rice\",\"calories\":385,\"proteinGrams\":38.5,\"carbsGrams\":0,\"fatGrams\":null}"}}}}));
    }));
    var service=new FoodAiService(groqHttp,config,estimates);
    var result=await service.AnalyzeAsync(new byte[]{1},"image/jpeg",385,default,"1");
    Assert(result.WeightGrams==385 && result.Calories==385 && result.Nutrition!.Source=="Groq Vision");
    var reference=estimates.Read(result.Nutrition!.AnalysisToken!,"1",true);
    Assert(reference.Scale(200).Value(1008,"kcal")==200 && reference.Value(1004,"g")==null && reference.Value(1005,"g")==0);
    await Throws<ArgumentException>(()=>service.AnalyzeAsync(new byte[]{1},"image/jpeg",null,default,"1"));
    await Throws<ArgumentException>(()=>Task.FromResult(estimates.Read(result.Nutrition.AnalysisToken!,"2",true)));
    await Throws<ArgumentException>(()=>Task.FromResult(estimates.Read("tampered", "1",true)));
});
Test("server saves canonical nutrients, per-user scan identity and old/manual meals", async () =>
{
    using var http=new HttpClient(new Handler(_=>Json(fixture)));
    var usda=new UsdaFoodService(http,config,new MemoryCache(new MemoryCacheOptions()));
    var options=new DbContextOptionsBuilder<CalFitDbContext>().UseSqlite("Data Source=:memory:").Options;
    await using var db=new CalFitDbContext(options); await db.Database.OpenConnectionAsync();await db.Database.EnsureCreatedAsync();
    db.Users.AddRange(new User{Id=1,Name="A",Email="a@example.invalid",PasswordHash="not-a-real-hash"},new User{Id=2,Name="B",Email="b@example.invalid",PasswordHash="not-a-real-hash"});await db.SaveChangesAsync();
    var service=new MealService(db,usda,estimates);
    var request=new CreateMealRequest{FdcId=123,ScanId="scan-1",FoodName="Rice",MealType="Lunch",WeightGrams=385,Calories=99999,ProteinGrams=999};
    var meal=await service.AddAsync(request,1);Assert(meal.Calories==385 && meal.ProteinGrams==38.5 && meal.Nutrition!.Value(1089,"mg")==null);
    db.ChangeTracker.Clear();var restored=await db.Meals.SingleAsync();Assert(restored.Nutrition!.Nutrients.Any(n=>n.Id==1185));
    var replay=await service.AddAsync(request,1);Assert(replay.Id==meal.Id && await db.Meals.CountAsync()==1);
    await service.AddAsync(request,2);Assert(await db.Meals.CountAsync()==2);
    request.WeightGrams=400;await Throws<ScanConflictException>(()=>service.AddAsync(request,1));
    var legacy=await service.AddAsync(new(){FoodName="Manual food",WeightGrams=0,Calories=100},1);Assert(legacy.Nutrition==null);
    var summary=DashboardService.NutritionTotals(new(){meal,legacy});
    Assert(summary.Single(n=>n.Id==1089).Amount==null && summary.Single(n=>n.Id==1093).Amount==0 && summary.Single(n=>n.Id==1093).KnownMeals==1);
});
Test("Groq meal saves trusted scaled estimates, rejects cross-user tokens, and deduplicates scans", async () =>
{
    using var http=new HttpClient(new Handler(_=>throw new Exception("USDA must not be called")));
    var usda=new UsdaFoodService(http,config,new MemoryCache(new MemoryCacheOptions()));
    await using var db=new CalFitDbContext(new DbContextOptionsBuilder<CalFitDbContext>().UseSqlite("Data Source=:memory:").Options);
    await db.Database.OpenConnectionAsync();await db.Database.EnsureCreatedAsync();
    db.Users.AddRange(new User{Id=1,Name="A",Email="a@example.invalid",PasswordHash="test"},new User{Id=2,Name="B",Email="b@example.invalid",PasswordHash="test"});await db.SaveChangesAsync();
    var source=Reference() with {Source="Groq Vision", FdcId=0, EstimateId="estimate-1"};
    var request=new CreateMealRequest{AnalysisToken=estimates.Issue(source,"1"),ScanId="groq-scan",FoodName="Rice",WeightGrams=14,Calories=9999};
    var service=new MealService(db,usda,estimates);
    var meal=await service.AddAsync(request,1);Assert(meal.Calories==14 && meal.Nutrition!.Source=="Groq Vision" && meal.Nutrition.AnalysisToken==null);
    Assert((await service.AddAsync(request,1)).Id==meal.Id && await db.Meals.CountAsync()==1);
    await Throws<ArgumentException>(()=>service.AddAsync(request,2));
    request.WeightGrams=15;await Throws<ScanConflictException>(()=>service.AddAsync(request,1));
});
Test("recorded live USDA reference parses canonical units and true zero vitamin D", () =>
{
    using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures/usda-171077.json")));
    var scaled=UsdaFoodService.ParseReference(doc.RootElement).Scale(200);
    Assert(scaled.FdcId==171077 && scaled.Value(1008,"kcal")==240 && scaled.Value(1003,"g")==45);
    Assert(scaled.Value(1093,"mg")==90 && scaled.Value(1106,"µg")==18 && scaled.Value(1114,"µg")==0);
    return Task.CompletedTask;
});
Test("explicit null USDA amount is unavailable rather than a parser failure", () =>
{
    using var doc=JsonDocument.Parse(fixture.Replace("\"amount\":10}", "\"amount\":null}"));
    Assert(UsdaFoodService.ParseReference(doc.RootElement).Scale(100).Value(1003,"g")==null);return Task.CompletedTask;
});
Test("Groq fenced JSON is accepted; truncated, empty and invalid schemas are rejected", async () =>
{
    string Envelope(string? output, string finish = "stop") => JsonSerializer.Serialize(new { choices = new[] { new { finish_reason = finish, message = new { content = output } } } });
    Assert(FoodAiService.ParseIdentification(Envelope("```json\n{\"isFood\":true,\"foodName\":\"Rice\"}\n```" )).FoodName == "Rice");
    foreach (string text in new[] { Envelope(null), Envelope(""), Envelope("{}"), Envelope("[]"), Envelope("not JSON"), Envelope("{\"isFood\":true}"), Envelope("{\"isFood\":false}", "length") })
        await Throws<InvalidDataException>(() => Task.FromResult(FoodAiService.ParseIdentification(text)));
    Assert(!FoodAiService.ParseIdentification(Envelope("{\"isFood\":false}")).IsFood);
});
Test("Groq 429 details reach the existing app without invented retry times or organization IDs", async () =>
{
    foreach (var example in new[]{("output tokens per minute (OTPM)", "output-token-per-minute limit"), ("tokens per day (TPD)", "daily token limit"), ("requests per minute (RPM)", "request-per-minute limit")})
    {
        using var response=new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter=new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(125));
        var error=FoodProviderRateLimitException.From(response,JsonSerializer.Serialize(new {error=new {message="org_PRIVATE: " + example.Item1}}));
        Assert(error.Category==example.Item2 && error.RetrySeconds==125 && !error.UserMessage.Contains("PRIVATE"));
    }
    using var unknown=new HttpResponseMessage(HttpStatusCode.TooManyRequests);
    Assert(FoodProviderRateLimitException.From(unknown,"not JSON").RetrySeconds==null);
    var oversized=FoodProviderRateLimitException.From(unknown,"{\"error\":{\"message\":\"Request too large on tokens per minute (TPM)\"}}");
    Assert(oversized.RequestTooLarge && oversized.UserMessage.Contains("Reduce the request"));
    using var groqHttp=new HttpClient(new Handler(_=>{
        var response=Json("{\"error\":{\"message\":\"tokens per minute (TPM)\"}}");
        response.StatusCode=HttpStatusCode.TooManyRequests;
        response.Headers.RetryAfter=new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(125));return response;
    }));
    using var usdaHttp=new HttpClient(new Handler(_=>throw new Exception("Unexpected USDA call")));
    var controller=new CalFit.Api.Controllers.FoodAiController(new FoodAiService(groqHttp,config,estimates),new UsdaFoodService(usdaHttp,config,new MemoryCache(new MemoryCacheOptions())));
    var context=new Microsoft.AspNetCore.Http.DefaultHttpContext();
    context.User=new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(new[]{new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier,"1")},"test"));
    controller.ControllerContext=new Microsoft.AspNetCore.Mvc.ControllerContext{HttpContext=context};
    using var stream=new MemoryStream(new byte[]{1});
    var file=new Microsoft.AspNetCore.Http.FormFile(stream,0,1,"image","test.jpg"){Headers=new Microsoft.AspNetCore.Http.HeaderDictionary(),ContentType="image/jpeg"};
    var result=(Microsoft.AspNetCore.Mvc.ObjectResult)await controller.AnalyzeFood(file,14,default);
    Assert(result.StatusCode==503 && result.Value!.ToString()!.Contains("token-per-minute limit") && context.Response.Headers.RetryAfter=="125");
});
int failed=0;foreach(var (name,action) in tests){try{await action();Console.WriteLine("PASS "+name);}catch(Exception ex){failed++;Console.WriteLine("FAIL "+name+"\n"+ex);}}
Console.WriteLine($"{tests.Count-failed}/{tests.Count} passed");return failed==0?0:1;
static HttpResponseMessage Json(string text)=>new(HttpStatusCode.OK){Content=new StringContent(text,Encoding.UTF8,"application/json")};
sealed class Handler(Func<HttpRequestMessage,HttpResponseMessage> handler):HttpMessageHandler
{protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken ct)=>Task.FromResult(handler(r));}
