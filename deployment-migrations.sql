IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007170748_InitialCreate'
)
BEGIN
    CREATE TABLE [Users] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(max) NOT NULL,
        [Email] nvarchar(max) NOT NULL,
        [PasswordHash] nvarchar(max) NOT NULL,
        [CalorieGoal] int NOT NULL,
        [ProteinGoal] float NOT NULL,
        [CarbsGoal] float NOT NULL,
        [FatGoal] float NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Users] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007170748_InitialCreate'
)
BEGIN
    CREATE TABLE [Meals] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [FoodName] nvarchar(max) NOT NULL,
        [MealType] nvarchar(max) NOT NULL,
        [WeightGrams] float NOT NULL,
        [Calories] int NOT NULL,
        [ProteinGrams] float NOT NULL,
        [CarbsGrams] float NOT NULL,
        [FatGrams] float NOT NULL,
        [ImageUrl] nvarchar(max) NULL,
        [AiConfidence] float NULL,
        [CreateAT] datetime2 NOT NULL,
        CONSTRAINT [PK_Meals] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Meals_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007170748_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Meals_UserId] ON [Meals] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007170748_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261007170748_InitialCreate', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261012154636_AddUserBodyMeasurements'
)
BEGIN
    ALTER TABLE [Users] ADD [HeightCm] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261012154636_AddUserBodyMeasurements'
)
BEGIN
    ALTER TABLE [Users] ADD [WeightKg] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261012154636_AddUserBodyMeasurements'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261012154636_AddUserBodyMeasurements', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202183942_AddUsdaNutritionAndScanIdentity'
)
BEGIN
    ALTER TABLE [Meals] ADD [NutritionJson] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202183942_AddUsdaNutritionAndScanIdentity'
)
BEGIN
    ALTER TABLE [Meals] ADD [ScanId] nvarchar(200) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202183942_AddUsdaNutritionAndScanIdentity'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Meals_UserId_ScanId] ON [Meals] ([UserId], [ScanId]) WHERE [ScanId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202183942_AddUsdaNutritionAndScanIdentity'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261202183942_AddUsdaNutritionAndScanIdentity', N'10.0.12');
END;

COMMIT;
GO

