BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20270101165209_Week10IntakesAndIdempotency'
)
BEGIN
    CREATE TABLE [IdempotencyKeys] (
        [Key] varchar(64) NOT NULL,
        [Method] varchar(8) NOT NULL,
        [Path] nvarchar(256) NOT NULL,
        [UserName] nvarchar(100) NULL,
        [DeviceId] varchar(64) NULL,
        [StatusCode] int NOT NULL,
        [ContentType] varchar(100) NULL,
        [ResponseBody] nvarchar(max) NULL,
        [Location] nvarchar(256) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        [CompletedAtUtc] datetime2(3) NULL,
        CONSTRAINT [PK_IdempotencyKeys] PRIMARY KEY ([Key])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20270101165209_Week10IntakesAndIdempotency'
)
BEGIN
    CREATE TABLE [Intakes] (
        [Id] uniqueidentifier NOT NULL,
        [TrackingNumber] varchar(12) NOT NULL,
        [Condition] varchar(16) NOT NULL,
        [Notes] nvarchar(500) NULL,
        [Latitude] float NULL,
        [Longitude] float NULL,
        [AccuracyMetres] float NULL,
        [CapturedAtUtc] datetime2(3) NOT NULL,
        [ReceivedAtUtc] datetime2(3) NOT NULL,
        [DeviceId] varchar(64) NULL,
        [IdempotencyKey] varchar(64) NULL,
        CONSTRAINT [PK_Intakes] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Intakes_Condition] CHECK ([Condition] IN ('Good','Damaged','Wet','Opened')),
        CONSTRAINT [CK_Intakes_TrackingNumber] CHECK ([TrackingNumber] LIKE 'APX-[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]')
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20270101165209_Week10IntakesAndIdempotency'
)
BEGIN
    CREATE INDEX [IX_IdempotencyKeys_CreatedAtUtc] ON [IdempotencyKeys] ([CreatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20270101165209_Week10IntakesAndIdempotency'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Intakes_IdempotencyKey] ON [Intakes] ([IdempotencyKey]) WHERE [IdempotencyKey] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20270101165209_Week10IntakesAndIdempotency'
)
BEGIN
    CREATE INDEX [IX_Intakes_TrackingNumber_CapturedAtUtc] ON [Intakes] ([TrackingNumber], [CapturedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20270101165209_Week10IntakesAndIdempotency'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20270101165209_Week10IntakesAndIdempotency', N'10.0.14');
END;

COMMIT;
GO

