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
INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260207042515_InitialCreate', N'9.0.9');

CREATE TABLE [BookNotes] (
    [Id] uniqueidentifier NOT NULL,
    [BookId] nvarchar(450) NOT NULL,
    [UserId] nvarchar(450) NOT NULL,
    [PageNumber] int NOT NULL,
    [StartOffset] int NOT NULL,
    [EndOffset] int NOT NULL,
    [SelectedText] nvarchar(max) NULL,
    [Prefix] nvarchar(max) NULL,
    [Suffix] nvarchar(max) NULL,
    [HighlightKey] nvarchar(100) NOT NULL,
    [Color] nvarchar(20) NOT NULL,
    [Content] nvarchar(max) NULL,
    [IsDeleted] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NULL,
    CONSTRAINT [PK_BookNotes] PRIMARY KEY ([Id])
);

CREATE INDEX [IX_BookNotes_BookId_UserId_PageNumber] ON [BookNotes] ([BookId], [UserId], [PageNumber]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260207043101_AddBookNotesTable', N'9.0.9');

CREATE TABLE [BookReports] (
    [Id] nvarchar(450) NOT NULL,
    [BookId] nvarchar(450) NOT NULL,
    [UserId] nvarchar(max) NOT NULL,
    [Content] nvarchar(1000) NOT NULL,
    [PageNumber] int NULL,
    [Status] int NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [ResolvedAt] datetime2 NULL,
    [AdminNote] nvarchar(max) NULL,
    CONSTRAINT [PK_BookReports] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_BookReports_Books_BookId] FOREIGN KEY ([BookId]) REFERENCES [Books] ([Id]) ON DELETE CASCADE
);

CREATE INDEX [IX_BookReports_BookId] ON [BookReports] ([BookId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260223020936_AddBookReports', N'9.0.9');

CREATE TABLE [BookRentals] (
    [Id] nvarchar(450) NOT NULL,
    [UserId] nvarchar(450) NOT NULL,
    [BookId] nvarchar(max) NOT NULL,
    [StartDate] datetime2 NOT NULL,
    [ExpireDate] datetime2 NOT NULL,
    [IsActive] bit NOT NULL,
    [CoinsPaid] int NOT NULL,
    CONSTRAINT [PK_BookRentals] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_BookRentals_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [CoinTransactions] (
    [Id] nvarchar(450) NOT NULL,
    [UserId] nvarchar(450) NOT NULL,
    [Amount] int NOT NULL,
    [Type] nvarchar(50) NOT NULL,
    [ReferenceId] nvarchar(max) NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_CoinTransactions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_CoinTransactions_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [UserWallets] (
    [Id] nvarchar(450) NOT NULL,
    [UserId] nvarchar(450) NOT NULL,
    [Balance] int NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_UserWallets] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_UserWallets_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
);

CREATE INDEX [IX_BookRentals_UserId] ON [BookRentals] ([UserId]);

CREATE INDEX [IX_CoinTransactions_UserId] ON [CoinTransactions] ([UserId]);

CREATE UNIQUE INDEX [IX_UserWallets_UserId] ON [UserWallets] ([UserId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260223092054_AddWalletAndRentalSystem', N'9.0.9');

DROP INDEX [IX_BookRentals_UserId] ON [BookRentals];

DECLARE @var sysname;
SELECT @var = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[BookRentals]') AND [c].[name] = N'BookId');
IF @var IS NOT NULL EXEC(N'ALTER TABLE [BookRentals] DROP CONSTRAINT [' + @var + '];');
ALTER TABLE [BookRentals] ALTER COLUMN [BookId] nvarchar(450) NOT NULL;

CREATE TABLE [RentalPlans] (
    [Id] nvarchar(450) NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [Coins] int NOT NULL,
    [Days] int NOT NULL,
    [BonusDays] int NULL,
    [IsActive] bit NOT NULL,
    [SortOrder] int NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_RentalPlans] PRIMARY KEY ([Id])
);

CREATE UNIQUE INDEX [IX_Users_CitizenId] ON [Users] ([CitizenId]);

CREATE INDEX [IX_BookRentals_UserId_BookId] ON [BookRentals] ([UserId], [BookId]);

CREATE INDEX [IX_RentalPlans_IsActive] ON [RentalPlans] ([IsActive]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260224021126_AddRentalPlan', N'9.0.9');

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260224022341_SeedRentalPlans', N'9.0.9');

ALTER TABLE [Books] ADD [RowVersion] rowversion NOT NULL;

CREATE INDEX [IX_RentalPlans_SortOrder] ON [RentalPlans] ([SortOrder]);

CREATE INDEX [IX_CoinTransactions_CreatedAt] ON [CoinTransactions] ([CreatedAt]);

CREATE INDEX [IX_BookRentals_UserId_IsActive] ON [BookRentals] ([UserId], [IsActive]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260224025955_AddBookConcurrency', N'9.0.9');

CREATE TABLE [ForumCategories] (
    [Id] nvarchar(450) NOT NULL,
    [Name] nvarchar(max) NOT NULL,
    [Description] nvarchar(max) NULL,
    [Order] int NOT NULL,
    CONSTRAINT [PK_ForumCategories] PRIMARY KEY ([Id])
);

CREATE TABLE [ForumTopics] (
    [Id] nvarchar(450) NOT NULL,
    [Title] nvarchar(max) NOT NULL,
    [UserId] nvarchar(450) NOT NULL,
    [CategoryId] nvarchar(450) NOT NULL,
    [BookId] nvarchar(450) NULL,
    [Views] int NOT NULL,
    [IsPinned] bit NOT NULL,
    [IsLocked] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_ForumTopics] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ForumTopics_Books_BookId] FOREIGN KEY ([BookId]) REFERENCES [Books] ([Id]) ON DELETE SET NULL,
    CONSTRAINT [FK_ForumTopics_ForumCategories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [ForumCategories] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_ForumTopics_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [ForumPosts] (
    [Id] nvarchar(450) NOT NULL,
    [TopicId] nvarchar(450) NOT NULL,
    [UserId] nvarchar(450) NOT NULL,
    [Content] nvarchar(max) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NULL,
    CONSTRAINT [PK_ForumPosts] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ForumPosts_ForumTopics_TopicId] FOREIGN KEY ([TopicId]) REFERENCES [ForumTopics] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_ForumPosts_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);

CREATE INDEX [IX_BookRentals_BookId] ON [BookRentals] ([BookId]);

CREATE INDEX [IX_ForumPosts_TopicId] ON [ForumPosts] ([TopicId]);

CREATE INDEX [IX_ForumPosts_UserId] ON [ForumPosts] ([UserId]);

CREATE INDEX [IX_ForumTopics_BookId] ON [ForumTopics] ([BookId]);

CREATE INDEX [IX_ForumTopics_CategoryId] ON [ForumTopics] ([CategoryId]);

CREATE INDEX [IX_ForumTopics_UserId] ON [ForumTopics] ([UserId]);

ALTER TABLE [BookRentals] ADD CONSTRAINT [FK_BookRentals_Books_BookId] FOREIGN KEY ([BookId]) REFERENCES [Books] ([Id]) ON DELETE CASCADE;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260226171825_AddForumModule', N'9.0.9');

IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Description', N'Name', N'Order') AND [object_id] = OBJECT_ID(N'[ForumCategories]'))
    SET IDENTITY_INSERT [ForumCategories] ON;
INSERT INTO [ForumCategories] ([Id], [Description], [Name], [Order])
VALUES (N'1', NULL, N'Thông báo', 1),
(N'2', NULL, N'Hỏi đáp', 2),
(N'3', NULL, N'Thảo luận sách', 3),
(N'4', NULL, N'Góc học tập', 4),
(N'5', NULL, N'Góp ý hệ thống', 5);
IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Description', N'Name', N'Order') AND [object_id] = OBJECT_ID(N'[ForumCategories]'))
    SET IDENTITY_INSERT [ForumCategories] OFF;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260227014206_SeedForumCategories', N'9.0.9');

DELETE FROM [ForumCategories]
WHERE [Id] = N'1';
SELECT @@ROWCOUNT;


DELETE FROM [ForumCategories]
WHERE [Id] = N'2';
SELECT @@ROWCOUNT;


DELETE FROM [ForumCategories]
WHERE [Id] = N'3';
SELECT @@ROWCOUNT;


DELETE FROM [ForumCategories]
WHERE [Id] = N'4';
SELECT @@ROWCOUNT;


DELETE FROM [ForumCategories]
WHERE [Id] = N'5';
SELECT @@ROWCOUNT;


CREATE TABLE [ForumPostReactions] (
    [Id] nvarchar(450) NOT NULL,
    [PostId] nvarchar(450) NOT NULL,
    [UserId] nvarchar(450) NOT NULL,
    [Type] nvarchar(max) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_ForumPostReactions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ForumPostReactions_ForumPosts_PostId] FOREIGN KEY ([PostId]) REFERENCES [ForumPosts] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_ForumPostReactions_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);

CREATE UNIQUE INDEX [IX_ForumPostReactions_PostId_UserId] ON [ForumPostReactions] ([PostId], [UserId]);

CREATE INDEX [IX_ForumPostReactions_UserId] ON [ForumPostReactions] ([UserId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260227021441_AddForumPostReaction', N'9.0.9');

ALTER TABLE [ForumPosts] ADD [ParentId] nvarchar(450) NULL;

CREATE INDEX [IX_ForumPosts_ParentId] ON [ForumPosts] ([ParentId]);

ALTER TABLE [ForumPosts] ADD CONSTRAINT [FK_ForumPosts_ForumPosts_ParentId] FOREIGN KEY ([ParentId]) REFERENCES [ForumPosts] ([Id]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260227022009_AddForumPostReplies', N'9.0.9');

CREATE TABLE [Notifications] (
    [Id] nvarchar(450) NOT NULL,
    [UserId] nvarchar(450) NOT NULL,
    [Title] nvarchar(max) NOT NULL,
    [Content] nvarchar(max) NOT NULL,
    [Url] nvarchar(max) NULL,
    [IsRead] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Notifications] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Notifications_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
);

CREATE INDEX [IX_Notifications_UserId_IsRead] ON [Notifications] ([UserId], [IsRead]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260227025231_AddNotification', N'9.0.9');

ALTER TABLE [Notifications] ADD [TargetId] nvarchar(max) NULL;

ALTER TABLE [Notifications] ADD [Type] nvarchar(max) NOT NULL DEFAULT N'';

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260227030240_UpdateNotification', N'9.0.9');

CREATE TABLE [ForumReport] (
    [Id] nvarchar(450) NOT NULL,
    [PostId] nvarchar(450) NOT NULL,
    [UserId] nvarchar(450) NOT NULL,
    [Reason] nvarchar(max) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_ForumReport] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ForumReport_ForumPosts_PostId] FOREIGN KEY ([PostId]) REFERENCES [ForumPosts] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_ForumReport_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);

CREATE INDEX [IX_ForumReport_PostId] ON [ForumReport] ([PostId]);

CREATE INDEX [IX_ForumReport_UserId] ON [ForumReport] ([UserId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260227030813_AddForumReport', N'9.0.9');

ALTER TABLE [ForumReport] DROP CONSTRAINT [FK_ForumReport_ForumPosts_PostId];

ALTER TABLE [ForumReport] DROP CONSTRAINT [FK_ForumReport_Users_UserId];

ALTER TABLE [ForumReport] DROP CONSTRAINT [PK_ForumReport];

EXEC sp_rename N'[ForumReport]', N'ForumReports', 'OBJECT';

EXEC sp_rename N'[ForumReports].[IX_ForumReport_UserId]', N'IX_ForumReports_UserId', 'INDEX';

EXEC sp_rename N'[ForumReports].[IX_ForumReport_PostId]', N'IX_ForumReports_PostId', 'INDEX';

ALTER TABLE [ForumReports] ADD CONSTRAINT [PK_ForumReports] PRIMARY KEY ([Id]);

ALTER TABLE [ForumReports] ADD CONSTRAINT [FK_ForumReports_ForumPosts_PostId] FOREIGN KEY ([PostId]) REFERENCES [ForumPosts] ([Id]) ON DELETE CASCADE;

ALTER TABLE [ForumReports] ADD CONSTRAINT [FK_ForumReports_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260227032015_UpdateAfterForumReport', N'9.0.9');

ALTER TABLE [ForumTopics] ADD [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [ForumPosts] ADD [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260227040210_AddIsDeletedToForumTopic', N'9.0.9');

CREATE TABLE [ForumTags] (
    [Id] nvarchar(450) NOT NULL,
    [Name] nvarchar(max) NOT NULL,
    CONSTRAINT [PK_ForumTags] PRIMARY KEY ([Id])
);

CREATE TABLE [ForumTopicTags] (
    [TopicId] nvarchar(450) NOT NULL,
    [TagId] nvarchar(450) NOT NULL,
    CONSTRAINT [PK_ForumTopicTags] PRIMARY KEY ([TopicId], [TagId]),
    CONSTRAINT [FK_ForumTopicTags_ForumTags_TagId] FOREIGN KEY ([TagId]) REFERENCES [ForumTags] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_ForumTopicTags_ForumTopics_TopicId] FOREIGN KEY ([TopicId]) REFERENCES [ForumTopics] ([Id]) ON DELETE CASCADE
);

CREATE INDEX [IX_ForumTopicTags_TagId] ON [ForumTopicTags] ([TagId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260227040837_AddForumTags', N'9.0.9');

ALTER TABLE [ForumTopics] ADD [LikeCount] int NOT NULL DEFAULT 0;

ALTER TABLE [ForumTopics] ADD [ReplyCount] int NOT NULL DEFAULT 0;

ALTER TABLE [ForumCategories] ADD [CreatedAt] datetime2 NOT NULL DEFAULT '0001-01-01T00:00:00.0000000';

ALTER TABLE [ForumCategories] ADD [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [ForumCategories] ADD [IsHidden] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [ForumCategories] ADD [IsLocked] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [ForumCategories] ADD [ParentId] nvarchar(450) NULL;

CREATE INDEX [IX_ForumCategories_ParentId] ON [ForumCategories] ([ParentId]);

ALTER TABLE [ForumCategories] ADD CONSTRAINT [FK_ForumCategories_ForumCategories_ParentId] FOREIGN KEY ([ParentId]) REFERENCES [ForumCategories] ([Id]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260227153732_UpdateForumCategory', N'9.0.9');

ALTER TABLE [ForumPosts] ADD [LikeCount] int NOT NULL DEFAULT 0;

ALTER TABLE [ForumPosts] ADD [ReportCount] int NOT NULL DEFAULT 0;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260228082459_AddForumPostCounters', N'9.0.9');

EXEC sp_rename N'[RefreshTokens].[Token]', N'TokenHash', 'COLUMN';

EXEC sp_rename N'[RefreshTokens].[IX_RefreshTokens_Token]', N'IX_RefreshTokens_TokenHash', 'INDEX';

ALTER TABLE [RefreshTokens] ADD [CreatedAt] datetime2 NOT NULL DEFAULT '0001-01-01T00:00:00.0000000';

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260302032950_UpdateRefreshTokenModel', N'9.0.9');

ALTER TABLE [ForumTopics] ADD [UpdatedAt] datetime2 NULL;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260303090306_AddUpdatedAtToForumTopic', N'9.0.9');

ALTER TABLE [ForumReports] ADD [IsResolved] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [ForumReports] ADD [ResolvedAt] datetime2 NULL;

ALTER TABLE [ForumReports] ADD [ResolvedBy] nvarchar(max) NULL;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260304031630_UpdateForumReportModeration', N'9.0.9');

ALTER TABLE [ForumCategories] DROP CONSTRAINT [FK_ForumCategories_ForumCategories_ParentId];

ALTER TABLE [ForumPosts] DROP CONSTRAINT [FK_ForumPosts_ForumPosts_ParentId];

DROP INDEX [IX_ForumReports_PostId] ON [ForumReports];

ALTER TABLE [ForumTopics] ADD [LastActivityAt] datetime2 NOT NULL DEFAULT '0001-01-01T00:00:00.0000000';

DECLARE @var1 sysname;
SELECT @var1 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ForumTags]') AND [c].[name] = N'Name');
IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [ForumTags] DROP CONSTRAINT [' + @var1 + '];');
ALTER TABLE [ForumTags] ALTER COLUMN [Name] nvarchar(450) NOT NULL;

ALTER TABLE [ForumPosts] ADD [IsTopicStarter] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [ForumPosts] ADD [Status] int NOT NULL DEFAULT 0;

CREATE INDEX [IX_Notifications_CreatedAt] ON [Notifications] ([CreatedAt]);

CREATE INDEX [IX_ForumTopics_CategoryId_CreatedAt] ON [ForumTopics] ([CategoryId], [CreatedAt]);

CREATE INDEX [IX_ForumTopics_IsPinned_CreatedAt] ON [ForumTopics] ([IsPinned], [CreatedAt]);

CREATE UNIQUE INDEX [IX_ForumTags_Name] ON [ForumTags] ([Name]);

CREATE UNIQUE INDEX [IX_ForumReports_PostId_UserId] ON [ForumReports] ([PostId], [UserId]);

CREATE INDEX [IX_ForumPosts_TopicId_CreatedAt] ON [ForumPosts] ([TopicId], [CreatedAt]);

ALTER TABLE [ForumCategories] ADD CONSTRAINT [FK_ForumCategories_ForumCategories_ParentId] FOREIGN KEY ([ParentId]) REFERENCES [ForumCategories] ([Id]) ON DELETE NO ACTION;

ALTER TABLE [ForumPosts] ADD CONSTRAINT [FK_ForumPosts_ForumPosts_ParentId] FOREIGN KEY ([ParentId]) REFERENCES [ForumPosts] ([Id]) ON DELETE NO ACTION;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260304044242_UpdateForumStructure', N'9.0.9');

DROP INDEX [IX_ForumCategories_ParentId] ON [ForumCategories];

DECLARE @var2 sysname;
SELECT @var2 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ForumCategories]') AND [c].[name] = N'Name');
IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [ForumCategories] DROP CONSTRAINT [' + @var2 + '];');
ALTER TABLE [ForumCategories] ALTER COLUMN [Name] nvarchar(100) NOT NULL;

DECLARE @var3 sysname;
SELECT @var3 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ForumCategories]') AND [c].[name] = N'Description');
IF @var3 IS NOT NULL EXEC(N'ALTER TABLE [ForumCategories] DROP CONSTRAINT [' + @var3 + '];');
ALTER TABLE [ForumCategories] ALTER COLUMN [Description] nvarchar(500) NULL;

CREATE INDEX [IX_ForumCategories_IsDeleted_IsHidden] ON [ForumCategories] ([IsDeleted], [IsHidden]);

CREATE INDEX [IX_ForumCategories_ParentId_Order] ON [ForumCategories] ([ParentId], [Order]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260304070723_OptimizeForumCategory', N'9.0.9');

CREATE TABLE [Carts] (
    [Id] int NOT NULL IDENTITY,
    [UserId] nvarchar(max) NOT NULL,
    [IsCheckedOut] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Carts] PRIMARY KEY ([Id])
);

CREATE TABLE [CartItems] (
    [Id] int NOT NULL IDENTITY,
    [CartId] int NOT NULL,
    [BookId] nvarchar(450) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_CartItems] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_CartItems_Books_BookId] FOREIGN KEY ([BookId]) REFERENCES [Books] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_CartItems_Carts_CartId] FOREIGN KEY ([CartId]) REFERENCES [Carts] ([Id]) ON DELETE CASCADE
);

CREATE INDEX [IX_CartItems_BookId] ON [CartItems] ([BookId]);

CREATE UNIQUE INDEX [IX_CartItems_CartId_BookId] ON [CartItems] ([CartId], [BookId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260306095400_AddCartSystem', N'9.0.9');

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260307021903_AddCartTables', N'9.0.9');

DECLARE @var4 sysname;
SELECT @var4 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[UserBookReads]') AND [c].[name] = N'UserId');
IF @var4 IS NOT NULL EXEC(N'ALTER TABLE [UserBookReads] DROP CONSTRAINT [' + @var4 + '];');
ALTER TABLE [UserBookReads] ALTER COLUMN [UserId] nvarchar(450) NOT NULL;

CREATE INDEX [IX_UserBookReads_UserId_BookId] ON [UserBookReads] ([UserId], [BookId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260307081737_AddIndexUserBookRead', N'9.0.9');

DECLARE @var5 sysname;
SELECT @var5 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Carts]') AND [c].[name] = N'UserId');
IF @var5 IS NOT NULL EXEC(N'ALTER TABLE [Carts] DROP CONSTRAINT [' + @var5 + '];');
ALTER TABLE [Carts] ALTER COLUMN [UserId] nvarchar(450) NOT NULL;

CREATE INDEX [IX_Carts_UserId] ON [Carts] ([UserId]);

ALTER TABLE [Carts] ADD CONSTRAINT [FK_Carts_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260309044940_CartIndexes', N'9.0.9');

ALTER TABLE [Books] ADD [AverageRating] float NOT NULL DEFAULT 0.0E0;

ALTER TABLE [Books] ADD [RatingCount] int NOT NULL DEFAULT 0;

CREATE TABLE [BookRatings] (
    [Id] nvarchar(450) NOT NULL,
    [BookId] nvarchar(450) NOT NULL,
    [UserId] nvarchar(450) NOT NULL,
    [Rating] int NOT NULL,
    [Review] nvarchar(1000) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [BookId1] nvarchar(450) NULL,
    CONSTRAINT [PK_BookRatings] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_BookRatings_Books_BookId] FOREIGN KEY ([BookId]) REFERENCES [Books] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_BookRatings_Books_BookId1] FOREIGN KEY ([BookId1]) REFERENCES [Books] ([Id])
);

CREATE UNIQUE INDEX [IX_BookRatings_BookId_UserId] ON [BookRatings] ([BookId], [UserId]);

CREATE INDEX [IX_BookRatings_BookId1] ON [BookRatings] ([BookId1]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260310031326_AddBookRatingStats', N'9.0.9');

ALTER TABLE [BookRatings] DROP CONSTRAINT [FK_BookRatings_Books_BookId1];

DROP INDEX [IX_BookRatings_BookId1] ON [BookRatings];

DECLARE @var6 sysname;
SELECT @var6 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[BookRatings]') AND [c].[name] = N'BookId1');
IF @var6 IS NOT NULL EXEC(N'ALTER TABLE [BookRatings] DROP CONSTRAINT [' + @var6 + '];');
ALTER TABLE [BookRatings] DROP COLUMN [BookId1];

DECLARE @var7 sysname;
SELECT @var7 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Books]') AND [c].[name] = N'AverageRating');
IF @var7 IS NOT NULL EXEC(N'ALTER TABLE [Books] DROP CONSTRAINT [' + @var7 + '];');
ALTER TABLE [Books] ALTER COLUMN [AverageRating] decimal(3,2) NOT NULL;

ALTER TABLE [BookRatings] ADD [HelpfulCount] int NOT NULL DEFAULT 0;

ALTER TABLE [BookRatings] ADD [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [BookRatings] ADD [IsHidden] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [BookRatings] ADD [UpdatedAt] datetime2 NULL;

CREATE INDEX [IX_BookRatings_BookId_CreatedAt] ON [BookRatings] ([BookId], [CreatedAt]);

CREATE INDEX [IX_BookRatings_UserId] ON [BookRatings] ([UserId]);

ALTER TABLE [BookRatings] ADD CONSTRAINT [FK_BookRatings_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260310033157_FixBookRatingRelation', N'9.0.9');

DROP TABLE [BookReports];

DROP TABLE [ForumReports];

CREATE TABLE [Reports] (
    [Id] int NOT NULL IDENTITY,
    [UserId] nvarchar(max) NOT NULL,
    [TargetType] nvarchar(max) NOT NULL,
    [TargetId] nvarchar(max) NOT NULL,
    [Reason] nvarchar(max) NOT NULL,
    [Description] nvarchar(max) NULL,
    [Status] nvarchar(max) NOT NULL,
    [AdminNote] nvarchar(max) NULL,
    [IsResolved] bit NOT NULL,
    [ResolvedBy] nvarchar(max) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [ResolvedAt] datetime2 NULL,
    CONSTRAINT [PK_Reports] PRIMARY KEY ([Id])
);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260310080949_CleanupOldReports', N'9.0.9');

ALTER TABLE [Reports] ADD [PageNumber] int NULL;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260311022942_AddPageNumberToReports', N'9.0.9');

DROP INDEX [IX_Notifications_UserId_IsRead] ON [Notifications];

DECLARE @var8 sysname;
SELECT @var8 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Notifications]') AND [c].[name] = N'Url');
IF @var8 IS NOT NULL EXEC(N'ALTER TABLE [Notifications] DROP CONSTRAINT [' + @var8 + '];');
ALTER TABLE [Notifications] ALTER COLUMN [Url] nvarchar(500) NULL;

DECLARE @var9 sysname;
SELECT @var9 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Notifications]') AND [c].[name] = N'Type');
IF @var9 IS NOT NULL EXEC(N'ALTER TABLE [Notifications] DROP CONSTRAINT [' + @var9 + '];');
ALTER TABLE [Notifications] ALTER COLUMN [Type] nvarchar(50) NOT NULL;

DECLARE @var10 sysname;
SELECT @var10 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Notifications]') AND [c].[name] = N'Title');
IF @var10 IS NOT NULL EXEC(N'ALTER TABLE [Notifications] DROP CONSTRAINT [' + @var10 + '];');
ALTER TABLE [Notifications] ALTER COLUMN [Title] nvarchar(200) NOT NULL;

DECLARE @var11 sysname;
SELECT @var11 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Notifications]') AND [c].[name] = N'TargetId');
IF @var11 IS NOT NULL EXEC(N'ALTER TABLE [Notifications] DROP CONSTRAINT [' + @var11 + '];');
ALTER TABLE [Notifications] ALTER COLUMN [TargetId] nvarchar(100) NULL;

DECLARE @var12 sysname;
SELECT @var12 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Notifications]') AND [c].[name] = N'Content');
IF @var12 IS NOT NULL EXEC(N'ALTER TABLE [Notifications] DROP CONSTRAINT [' + @var12 + '];');
ALTER TABLE [Notifications] ALTER COLUMN [Content] nvarchar(1000) NOT NULL;

ALTER TABLE [Notifications] ADD [DataJson] nvarchar(max) NULL;

ALTER TABLE [Notifications] ADD [DeduplicationKey] nvarchar(200) NULL;

ALTER TABLE [Notifications] ADD [GroupKey] nvarchar(100) NULL;

ALTER TABLE [Notifications] ADD [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [Notifications] ADD [Priority] int NOT NULL DEFAULT 0;

ALTER TABLE [Notifications] ADD [ReadAt] datetime2 NULL;

ALTER TABLE [Notifications] ADD [UpdatedAt] datetime2 NULL;

CREATE INDEX [IX_Notifications_DeduplicationKey] ON [Notifications] ([DeduplicationKey]);

CREATE INDEX [IX_Notifications_TargetId] ON [Notifications] ([TargetId]);

CREATE INDEX [IX_Notifications_Type] ON [Notifications] ([Type]);

CREATE INDEX [IX_Notifications_UserId_IsRead_CreatedAt] ON [Notifications] ([UserId], [IsRead], [CreatedAt]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260321073343_update_notification_index', N'9.0.9');

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260321100331_update_notification_fields', N'9.0.9');

CREATE TABLE [FriendRequests] (
    [Id] nvarchar(450) NOT NULL,
    [SenderId] nvarchar(450) NOT NULL,
    [ReceiverId] nvarchar(450) NOT NULL,
    [Status] nvarchar(20) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [RespondedAt] datetime2 NULL,
    CONSTRAINT [PK_FriendRequests] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_FriendRequests_Users_ReceiverId] FOREIGN KEY ([ReceiverId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FriendRequests_Users_SenderId] FOREIGN KEY ([SenderId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [Friends] (
    [Id] nvarchar(450) NOT NULL,
    [UserId1] nvarchar(450) NOT NULL,
    [UserId2] nvarchar(450) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Friends] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Friends_Users_UserId1] FOREIGN KEY ([UserId1]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Friends_Users_UserId2] FOREIGN KEY ([UserId2]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [Messages] (
    [Id] nvarchar(450) NOT NULL,
    [SenderId] nvarchar(450) NOT NULL,
    [ReceiverId] nvarchar(450) NOT NULL,
    [Content] nvarchar(2000) NOT NULL,
    [IsRead] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Messages] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Messages_Users_ReceiverId] FOREIGN KEY ([ReceiverId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Messages_Users_SenderId] FOREIGN KEY ([SenderId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);

CREATE INDEX [IX_FriendRequests_ReceiverId] ON [FriendRequests] ([ReceiverId]);

CREATE INDEX [IX_FriendRequests_SenderId] ON [FriendRequests] ([SenderId]);

CREATE UNIQUE INDEX [IX_Friends_UserId1_UserId2] ON [Friends] ([UserId1], [UserId2]);

CREATE INDEX [IX_Friends_UserId2] ON [Friends] ([UserId2]);

CREATE INDEX [IX_Messages_ReceiverId] ON [Messages] ([ReceiverId]);

CREATE INDEX [IX_Messages_SenderId] ON [Messages] ([SenderId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260331101859_AddFriendSystem', N'9.0.9');

CREATE INDEX [IX_Messages_CreatedAt] ON [Messages] ([CreatedAt]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260401084356_AddMessageIndex', N'9.0.9');

ALTER TABLE [Users] ADD [CurrentMembershipId] nvarchar(max) NULL;

CREATE TABLE [Organizations] (
    [Id] nvarchar(450) NOT NULL,
    [Name] nvarchar(max) NOT NULL,
    [Description] nvarchar(max) NULL,
    [Logo] nvarchar(max) NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Organizations] PRIMARY KEY ([Id])
);

CREATE TABLE [MembershipPlans] (
    [Id] nvarchar(450) NOT NULL,
    [Name] nvarchar(max) NOT NULL,
    [Type] nvarchar(max) NOT NULL,
    [Price] int NOT NULL,
    [Description] nvarchar(max) NULL,
    [BadgeColor] nvarchar(max) NULL,
    [Icon] nvarchar(max) NULL,
    [SortOrder] int NOT NULL,
    [MaxBooksPerMonth] int NOT NULL,
    [MaxConcurrentReading] int NOT NULL,
    [AllowVipBooks] bit NOT NULL,
    [MaxFriends] int NOT NULL,
    [MaxTopicsPerWeek] int NOT NULL,
    [AllowGroupChat] bit NOT NULL,
    [MonthlyCoins] int NOT NULL,
    [PrioritySupport] bit NOT NULL,
    [AllowExclusiveEvents] bit NOT NULL,
    [OrganizationId] nvarchar(450) NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_MembershipPlans] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_MembershipPlans_Organizations_OrganizationId] FOREIGN KEY ([OrganizationId]) REFERENCES [Organizations] ([Id]) ON DELETE SET NULL
);

CREATE TABLE [UserOrganizations] (
    [Id] nvarchar(450) NOT NULL,
    [UserId] nvarchar(450) NOT NULL,
    [OrganizationId] nvarchar(450) NOT NULL,
    [Role] nvarchar(max) NOT NULL,
    [JoinedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_UserOrganizations] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_UserOrganizations_Organizations_OrganizationId] FOREIGN KEY ([OrganizationId]) REFERENCES [Organizations] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_UserOrganizations_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [UserMemberships] (
    [Id] nvarchar(450) NOT NULL,
    [UserId] nvarchar(450) NOT NULL,
    [PlanId] nvarchar(450) NOT NULL,
    [StartDate] datetime2 NOT NULL,
    [ExpireDate] datetime2 NOT NULL,
    [IsActive] bit NOT NULL,
    [AutoRenew] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_UserMemberships] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_UserMemberships_MembershipPlans_PlanId] FOREIGN KEY ([PlanId]) REFERENCES [MembershipPlans] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_UserMemberships_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
);

CREATE INDEX [IX_MembershipPlans_OrganizationId] ON [MembershipPlans] ([OrganizationId]);

CREATE INDEX [IX_UserMemberships_PlanId] ON [UserMemberships] ([PlanId]);

CREATE UNIQUE INDEX [IX_UserMemberships_UserId] ON [UserMemberships] ([UserId]);

CREATE INDEX [IX_UserOrganizations_OrganizationId] ON [UserOrganizations] ([OrganizationId]);

CREATE INDEX [IX_UserOrganizations_UserId] ON [UserOrganizations] ([UserId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260404074338_membership_v1', N'9.0.9');

DROP INDEX [IX_UserMemberships_UserId] ON [UserMemberships];

DECLARE @var13 sysname;
SELECT @var13 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Users]') AND [c].[name] = N'CurrentMembershipId');
IF @var13 IS NOT NULL EXEC(N'ALTER TABLE [Users] DROP CONSTRAINT [' + @var13 + '];');
ALTER TABLE [Users] DROP COLUMN [CurrentMembershipId];

DECLARE @var14 sysname;
SELECT @var14 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[MembershipPlans]') AND [c].[name] = N'Type');
IF @var14 IS NOT NULL EXEC(N'ALTER TABLE [MembershipPlans] DROP CONSTRAINT [' + @var14 + '];');
ALTER TABLE [MembershipPlans] ALTER COLUMN [Type] nvarchar(50) NOT NULL;

DECLARE @var15 sysname;
SELECT @var15 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[MembershipPlans]') AND [c].[name] = N'Name');
IF @var15 IS NOT NULL EXEC(N'ALTER TABLE [MembershipPlans] DROP CONSTRAINT [' + @var15 + '];');
ALTER TABLE [MembershipPlans] ALTER COLUMN [Name] nvarchar(100) NOT NULL;

CREATE INDEX [IX_UserMemberships_UserId] ON [UserMemberships] ([UserId]);

CREATE INDEX [IX_UserMemberships_IsActive] ON [UserMemberships] ([IsActive]);

CREATE INDEX [IX_UserMemberships_ExpireDate] ON [UserMemberships] ([ExpireDate]);

CREATE INDEX [IX_UserMemberships_UserId_IsActive] ON [UserMemberships] ([UserId], [IsActive]);

CREATE UNIQUE INDEX [IX_MembershipPlans_PlanCode] ON [MembershipPlans] ([PlanCode]);

CREATE INDEX [IX_MembershipPlans_IsActive] ON [MembershipPlans] ([IsActive]);

CREATE INDEX [IX_MembershipPlans_Type] ON [MembershipPlans] ([Type]);

CREATE INDEX [IX_MembershipPlans_SortOrder] ON [MembershipPlans] ([SortOrder]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260407093204_Fix_PlanCode_Index', N'9.0.9');

DROP INDEX [IX_MembershipPlans_IsActive] ON [MembershipPlans];

DROP INDEX [IX_MembershipPlans_PlanCode] ON [MembershipPlans];

DROP INDEX [IX_MembershipPlans_SortOrder] ON [MembershipPlans];

DROP INDEX [IX_MembershipPlans_Type] ON [MembershipPlans];

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260407102815_FixMembershipRelation', N'9.0.9');

ALTER TABLE [MembershipPlans] ADD [AllowPhysicalBooks] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [MembershipPlans] ADD [MaxBorrowDays] int NOT NULL DEFAULT 0;

ALTER TABLE [MembershipPlans] ADD [MaxPhysicalBooks] int NOT NULL DEFAULT 0;

ALTER TABLE [MembershipPlans] ADD [MaxReservations] int NOT NULL DEFAULT 0;

CREATE TABLE [BookBorrows] (
    [Id] nvarchar(450) NOT NULL,
    [UserId] nvarchar(450) NOT NULL,
    [BookId] nvarchar(450) NOT NULL,
    [Format] int NOT NULL,
    [Status] int NOT NULL,
    [QueuePosition] int NULL,
    [BookCopyId] nvarchar(max) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [BorrowDate] datetime2 NULL,
    [DueDate] datetime2 NULL,
    [ReturnDate] datetime2 NULL,
    [LateDays] int NOT NULL,
    [LateFee] decimal(10,2) NOT NULL,
    [IsDeleted] bit NOT NULL,
    [DeletedAt] datetime2 NULL,
    [RowVersion] rowversion NOT NULL,
    [UserId1] nvarchar(450) NULL,
    CONSTRAINT [PK_BookBorrows] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_BookBorrows_Books_BookId] FOREIGN KEY ([BookId]) REFERENCES [Books] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_BookBorrows_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_BookBorrows_Users_UserId1] FOREIGN KEY ([UserId1]) REFERENCES [Users] ([Id])
);

CREATE INDEX [IX_BookBorrows_BookId_Status] ON [BookBorrows] ([BookId], [Status]);

CREATE INDEX [IX_BookBorrows_UserId_Status] ON [BookBorrows] ([UserId], [Status]);

CREATE INDEX [IX_BookBorrows_UserId1] ON [BookBorrows] ([UserId1]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260410074926_AddBookBorrow', N'9.0.9');

CREATE TABLE [WalletTransactions] (
    [Id] nvarchar(450) NOT NULL,
    [UserId] nvarchar(450) NOT NULL,
    [Amount] int NOT NULL,
    [BalanceAfter] int NOT NULL,
    [Type] nvarchar(450) NOT NULL,
    [Description] nvarchar(max) NOT NULL,
    [ReferenceId] nvarchar(max) NOT NULL,
    [ReferenceType] nvarchar(max) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_WalletTransactions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_WalletTransactions_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260423101509_add_wallet_transaction', N'9.0.9');

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260502031756_AddDurationDaysToMembershipPlan', N'9.0.9');

ALTER TABLE [UserMemberships] ADD [CurrentCycleStart] datetime2 NOT NULL DEFAULT '0001-01-01T00:00:00.0000000';

ALTER TABLE [UserMemberships] ADD [LastQuotaResetAt] datetime2 NOT NULL DEFAULT '0001-01-01T00:00:00.0000000';

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260504081231_AddQuotaCycleToUserMembership', N'9.0.9');

ALTER TABLE [MembershipPlans] ADD [Rank] int NOT NULL DEFAULT 0;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260505083821_AddRankToMembershipPlan', N'9.0.9');

CREATE TABLE [PaymentSettings] (
    [Id] uniqueidentifier NOT NULL,
    [BankName] nvarchar(100) NOT NULL,
    [BankCode] nvarchar(50) NOT NULL,
    [BankBin] nvarchar(20) NOT NULL,
    [AccountNumber] nvarchar(50) NOT NULL,
    [AccountName] nvarchar(255) NOT NULL,
    [QrTemplate] nvarchar(max) NULL,
    [IsEnabled] bit NOT NULL,
    [Priority] int NOT NULL,
    [CassoWebhookSecret] nvarchar(max) NULL,
    [TransferNote] nvarchar(max) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    [IsDeleted] bit NOT NULL,
    [DeletedAt] datetime2 NULL,
    CONSTRAINT [PK_PaymentSettings] PRIMARY KEY ([Id])
);

CREATE TABLE [PaymentTransactions] (
    [Id] uniqueidentifier NOT NULL,
    [BankTransactionId] nvarchar(255) NOT NULL,
    [Gateway] nvarchar(50) NOT NULL,
    [BankCode] nvarchar(50) NULL,
    [OrderCode] nvarchar(450) NOT NULL,
    [Amount] int NOT NULL,
    [RawPayload] nvarchar(max) NOT NULL,
    [Status] nvarchar(450) NOT NULL,
    [IsProcessed] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [ProcessedAt] datetime2 NULL,
    CONSTRAINT [PK_PaymentTransactions] PRIMARY KEY ([Id])
);

CREATE TABLE [TopupOrders] (
    [Id] uniqueidentifier NOT NULL,
    [OrderCode] nvarchar(100) NOT NULL,
    [UserId] nvarchar(450) NOT NULL,
    [Amount] int NOT NULL,
    [CoinAmount] int NOT NULL,
    [Status] nvarchar(50) NOT NULL,
    [Gateway] nvarchar(50) NULL,
    [BankCode] nvarchar(50) NULL,
    [BankTransactionId] nvarchar(255) NULL,
    [QrContent] nvarchar(max) NULL,
    [Note] nvarchar(max) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [ExpiredAt] datetime2 NULL,
    [PaidAt] datetime2 NULL,
    [CreditedAt] datetime2 NULL,
    CONSTRAINT [PK_TopupOrders] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_TopupOrders_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [PaymentQueues] (
    [Id] uniqueidentifier NOT NULL,
    [PaymentTransactionId] uniqueidentifier NOT NULL,
    [OrderCode] nvarchar(max) NOT NULL,
    [Status] nvarchar(450) NOT NULL,
    [RetryCount] int NOT NULL,
    [LastError] nvarchar(max) NULL,
    [IsLocked] bit NOT NULL,
    [LockedAt] datetime2 NULL,
    [CreatedAt] datetime2 NOT NULL,
    [ProcessedAt] datetime2 NULL,
    CONSTRAINT [PK_PaymentQueues] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PaymentQueues_PaymentTransactions_PaymentTransactionId] FOREIGN KEY ([PaymentTransactionId]) REFERENCES [PaymentTransactions] ([Id]) ON DELETE CASCADE
);

CREATE INDEX [IX_PaymentQueues_CreatedAt] ON [PaymentQueues] ([CreatedAt]);

CREATE INDEX [IX_PaymentQueues_IsLocked] ON [PaymentQueues] ([IsLocked]);

CREATE INDEX [IX_PaymentQueues_PaymentTransactionId] ON [PaymentQueues] ([PaymentTransactionId]);

CREATE INDEX [IX_PaymentQueues_Status] ON [PaymentQueues] ([Status]);

CREATE INDEX [IX_PaymentSettings_IsEnabled] ON [PaymentSettings] ([IsEnabled]);

CREATE INDEX [IX_PaymentSettings_Priority] ON [PaymentSettings] ([Priority]);

CREATE UNIQUE INDEX [IX_PaymentTransactions_BankTransactionId] ON [PaymentTransactions] ([BankTransactionId]);

CREATE INDEX [IX_PaymentTransactions_OrderCode] ON [PaymentTransactions] ([OrderCode]);

CREATE INDEX [IX_PaymentTransactions_Status] ON [PaymentTransactions] ([Status]);

CREATE UNIQUE INDEX [IX_TopupOrders_OrderCode] ON [TopupOrders] ([OrderCode]);

CREATE INDEX [IX_TopupOrders_Status] ON [TopupOrders] ([Status]);

CREATE INDEX [IX_TopupOrders_UserId] ON [TopupOrders] ([UserId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260515080559_AddPaymentSystemClean', N'9.0.9');

CREATE TABLE [PaymentPackages] (
    [Id] uniqueidentifier NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [Description] nvarchar(500) NULL,
    [Amount] int NOT NULL,
    [CoinAmount] int NOT NULL,
    [BonusCoin] int NOT NULL,
    [IsRecommended] bit NOT NULL,
    [IsActive] bit NOT NULL,
    [DisplayOrder] int NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    [IsDeleted] bit NOT NULL,
    [DeletedAt] datetime2 NULL,
    CONSTRAINT [PK_PaymentPackages] PRIMARY KEY ([Id])
);

CREATE INDEX [IX_PaymentPackages_DisplayOrder] ON [PaymentPackages] ([DisplayOrder]);

CREATE INDEX [IX_PaymentPackages_IsActive] ON [PaymentPackages] ([IsActive]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260518094530_UpdatePaymentPackage', N'9.0.9');

EXEC sp_rename N'[PaymentSettings].[CassoWebhookSecret]', N'ProviderName', 'COLUMN';

ALTER TABLE [PaymentSettings] ADD [ApiBaseUrl] nvarchar(max) NULL;

ALTER TABLE [PaymentSettings] ADD [ApiKey] nvarchar(max) NULL;

ALTER TABLE [PaymentSettings] ADD [ApiTimeoutSeconds] int NOT NULL DEFAULT 0;

ALTER TABLE [PaymentSettings] ADD [EnableAutoCredit] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [PaymentSettings] ADD [EnableBackgroundChecking] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [PaymentSettings] ADD [PollingIntervalSeconds] int NOT NULL DEFAULT 0;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260521065302_RefactorPaymentSettings', N'9.0.9');

EXEC sp_rename N'[PaymentTransactions].[RawPayload]', N'ProviderResponse', 'COLUMN';

EXEC sp_rename N'[PaymentTransactions].[Gateway]', N'ProviderName', 'COLUMN';

DECLARE @var16 sysname;
SELECT @var16 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[TopupOrders]') AND [c].[name] = N'Gateway');
IF @var16 IS NOT NULL EXEC(N'ALTER TABLE [TopupOrders] DROP CONSTRAINT [' + @var16 + '];');
ALTER TABLE [TopupOrders] ALTER COLUMN [Gateway] nvarchar(max) NULL;

ALTER TABLE [TopupOrders] ADD [BonusCoin] int NOT NULL DEFAULT 0;

ALTER TABLE [TopupOrders] ADD [ProviderName] nvarchar(50) NULL;

ALTER TABLE [TopupOrders] ADD [ProviderReference] nvarchar(max) NULL;

ALTER TABLE [TopupOrders] ADD [ProviderResponse] nvarchar(max) NULL;

ALTER TABLE [TopupOrders] ADD [ProviderTransactionId] nvarchar(max) NULL;

ALTER TABLE [TopupOrders] ADD [QrImageUrl] nvarchar(max) NULL;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260522102227_UpdatePaymentSystem', N'9.0.9');

DECLARE @var17 sysname;
SELECT @var17 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[TopupOrders]') AND [c].[name] = N'ExpiredAt');
IF @var17 IS NOT NULL EXEC(N'ALTER TABLE [TopupOrders] DROP CONSTRAINT [' + @var17 + '];');
UPDATE [TopupOrders] SET [ExpiredAt] = '0001-01-01T00:00:00.0000000' WHERE [ExpiredAt] IS NULL;
ALTER TABLE [TopupOrders] ALTER COLUMN [ExpiredAt] datetime2 NOT NULL;
ALTER TABLE [TopupOrders] ADD DEFAULT '0001-01-01T00:00:00.0000000' FOR [ExpiredAt];

DECLARE @var18 sysname;
SELECT @var18 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[PaymentSettings]') AND [c].[name] = N'TransferNote');
IF @var18 IS NOT NULL EXEC(N'ALTER TABLE [PaymentSettings] DROP CONSTRAINT [' + @var18 + '];');
ALTER TABLE [PaymentSettings] ALTER COLUMN [TransferNote] nvarchar(1000) NULL;

DECLARE @var19 sysname;
SELECT @var19 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[PaymentSettings]') AND [c].[name] = N'ProviderName');
IF @var19 IS NOT NULL EXEC(N'ALTER TABLE [PaymentSettings] DROP CONSTRAINT [' + @var19 + '];');
UPDATE [PaymentSettings] SET [ProviderName] = N'' WHERE [ProviderName] IS NULL;
ALTER TABLE [PaymentSettings] ALTER COLUMN [ProviderName] nvarchar(50) NOT NULL;
ALTER TABLE [PaymentSettings] ADD DEFAULT N'' FOR [ProviderName];

DECLARE @var20 sysname;
SELECT @var20 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[PaymentSettings]') AND [c].[name] = N'ApiKey');
IF @var20 IS NOT NULL EXEC(N'ALTER TABLE [PaymentSettings] DROP CONSTRAINT [' + @var20 + '];');
ALTER TABLE [PaymentSettings] ALTER COLUMN [ApiKey] nvarchar(500) NULL;

DECLARE @var21 sysname;
SELECT @var21 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[PaymentSettings]') AND [c].[name] = N'ApiBaseUrl');
IF @var21 IS NOT NULL EXEC(N'ALTER TABLE [PaymentSettings] DROP CONSTRAINT [' + @var21 + '];');
ALTER TABLE [PaymentSettings] ALTER COLUMN [ApiBaseUrl] nvarchar(500) NULL;

DECLARE @var22 sysname;
SELECT @var22 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Books]') AND [c].[name] = N'Type');
IF @var22 IS NOT NULL EXEC(N'ALTER TABLE [Books] DROP CONSTRAINT [' + @var22 + '];');
ALTER TABLE [Books] ALTER COLUMN [Type] nvarchar(50) NOT NULL;

DECLARE @var23 sysname;
SELECT @var23 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Books]') AND [c].[name] = N'Title');
IF @var23 IS NOT NULL EXEC(N'ALTER TABLE [Books] DROP CONSTRAINT [' + @var23 + '];');
ALTER TABLE [Books] ALTER COLUMN [Title] nvarchar(500) NOT NULL;

DECLARE @var24 sysname;
SELECT @var24 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Books]') AND [c].[name] = N'Slug');
IF @var24 IS NOT NULL EXEC(N'ALTER TABLE [Books] DROP CONSTRAINT [' + @var24 + '];');
ALTER TABLE [Books] ALTER COLUMN [Slug] nvarchar(500) NULL;

DECLARE @var25 sysname;
SELECT @var25 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Books]') AND [c].[name] = N'Language');
IF @var25 IS NOT NULL EXEC(N'ALTER TABLE [Books] DROP CONSTRAINT [' + @var25 + '];');
ALTER TABLE [Books] ALTER COLUMN [Language] nvarchar(100) NULL;

DECLARE @var26 sysname;
SELECT @var26 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Books]') AND [c].[name] = N'Isbn');
IF @var26 IS NOT NULL EXEC(N'ALTER TABLE [Books] DROP CONSTRAINT [' + @var26 + '];');
ALTER TABLE [Books] ALTER COLUMN [Isbn] nvarchar(50) NULL;

DECLARE @var27 sysname;
SELECT @var27 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Books]') AND [c].[name] = N'Image');
IF @var27 IS NOT NULL EXEC(N'ALTER TABLE [Books] DROP CONSTRAINT [' + @var27 + '];');
ALTER TABLE [Books] ALTER COLUMN [Image] nvarchar(1000) NULL;

DECLARE @var28 sysname;
SELECT @var28 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Books]') AND [c].[name] = N'AverageRating');
IF @var28 IS NOT NULL EXEC(N'ALTER TABLE [Books] DROP CONSTRAINT [' + @var28 + '];');
ALTER TABLE [Books] ALTER COLUMN [AverageRating] decimal(18,2) NOT NULL;

ALTER TABLE [Books] ADD [DeweyCode] nvarchar(50) NULL;

ALTER TABLE [Books] ADD [Edition] nvarchar(255) NULL;

ALTER TABLE [Books] ADD [Keywords] nvarchar(2000) NULL;

ALTER TABLE [Books] ADD [PhysicalDescription] nvarchar(1000) NULL;

ALTER TABLE [Books] ADD [PlaceOfPublication] nvarchar(255) NULL;

ALTER TABLE [Books] ADD [PublishYear] int NULL;

ALTER TABLE [Books] ADD [Subject] nvarchar(1000) NULL;

ALTER TABLE [Books] ADD [TotalPages] int NULL;

CREATE INDEX [IX_Books_Isbn] ON [Books] ([Isbn]);

CREATE INDEX [IX_Books_PublishYear] ON [Books] ([PublishYear]);

CREATE INDEX [IX_Books_Title] ON [Books] ([Title]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260618040553_UpgradeBookMetadata', N'9.0.9');

DECLARE @var29 sysname;
SELECT @var29 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Books]') AND [c].[name] = N'Subject');
IF @var29 IS NOT NULL EXEC(N'ALTER TABLE [Books] DROP CONSTRAINT [' + @var29 + '];');
ALTER TABLE [Books] DROP COLUMN [Subject];

DECLARE @var30 sysname;
SELECT @var30 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Publishers]') AND [c].[name] = N'Name');
IF @var30 IS NOT NULL EXEC(N'ALTER TABLE [Publishers] DROP CONSTRAINT [' + @var30 + '];');
ALTER TABLE [Publishers] ALTER COLUMN [Name] nvarchar(255) NOT NULL;

DECLARE @var31 sysname;
SELECT @var31 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Publishers]') AND [c].[name] = N'Address');
IF @var31 IS NOT NULL EXEC(N'ALTER TABLE [Publishers] DROP CONSTRAINT [' + @var31 + '];');
ALTER TABLE [Publishers] ALTER COLUMN [Address] nvarchar(500) NULL;

ALTER TABLE [Publishers] ADD [City] nvarchar(100) NULL;

ALTER TABLE [Publishers] ADD [Code] nvarchar(50) NULL;

ALTER TABLE [Publishers] ADD [Country] nvarchar(100) NULL;

ALTER TABLE [Publishers] ADD [Website] nvarchar(255) NULL;

ALTER TABLE [Books] ADD [AccessionNumber] nvarchar(50) NULL;

ALTER TABLE [Books] ADD [DocumentType] nvarchar(50) NULL;

DECLARE @var32 sysname;
SELECT @var32 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Authors]') AND [c].[name] = N'Name');
IF @var32 IS NOT NULL EXEC(N'ALTER TABLE [Authors] DROP CONSTRAINT [' + @var32 + '];');
ALTER TABLE [Authors] ALTER COLUMN [Name] nvarchar(255) NOT NULL;

ALTER TABLE [Authors] ADD [AlternativeName] nvarchar(500) NULL;

ALTER TABLE [Authors] ADD [BirthYear] nvarchar(max) NULL;

ALTER TABLE [Authors] ADD [DeathYear] nvarchar(max) NULL;

ALTER TABLE [Authors] ADD [Nationality] nvarchar(200) NULL;

CREATE TABLE [Subjects] (
    [Id] nvarchar(450) NOT NULL,
    [Name] nvarchar(255) NOT NULL,
    [Description] nvarchar(1000) NULL,
    [Code] nvarchar(50) NULL,
    [IsDeleted] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NULL,
    CONSTRAINT [PK_Subjects] PRIMARY KEY ([Id])
);

CREATE TABLE [BookSubjects] (
    [BookId] nvarchar(450) NOT NULL,
    [SubjectId] nvarchar(450) NOT NULL,
    CONSTRAINT [PK_BookSubjects] PRIMARY KEY ([BookId], [SubjectId]),
    CONSTRAINT [FK_BookSubjects_Books_BookId] FOREIGN KEY ([BookId]) REFERENCES [Books] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_BookSubjects_Subjects_SubjectId] FOREIGN KEY ([SubjectId]) REFERENCES [Subjects] ([Id]) ON DELETE CASCADE
);

CREATE INDEX [IX_Books_AccessionNumber] ON [Books] ([AccessionNumber]);

CREATE INDEX [IX_BookSubjects_BookId] ON [BookSubjects] ([BookId]);

CREATE INDEX [IX_BookSubjects_SubjectId] ON [BookSubjects] ([SubjectId]);

CREATE UNIQUE INDEX [IX_Subjects_Name] ON [Subjects] ([Name]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260618043406_AddSubjectSystem', N'9.0.9');

DROP INDEX [IX_Books_AccessionNumber] ON [Books];

DECLARE @var33 sysname;
SELECT @var33 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Books]') AND [c].[name] = N'AverageRating');
IF @var33 IS NOT NULL EXEC(N'ALTER TABLE [Books] DROP CONSTRAINT [' + @var33 + '];');
ALTER TABLE [Books] ALTER COLUMN [AverageRating] decimal(3,2) NOT NULL;

ALTER TABLE [Books] ADD [CallNumber] nvarchar(100) NULL;

ALTER TABLE [Books] ADD [CutterNumber] nvarchar(50) NULL;

ALTER TABLE [Books] ADD [Summary] nvarchar(max) NULL;

ALTER TABLE [Books] ADD [ThesisInfo] nvarchar(max) NULL;

CREATE UNIQUE INDEX [IX_Books_AccessionNumber] ON [Books] ([AccessionNumber]) WHERE [AccessionNumber] IS NOT NULL;

CREATE UNIQUE INDEX [IX_Books_Slug] ON [Books] ([Slug]) WHERE [Slug] IS NOT NULL;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260618104253_AddBookMetadata', N'9.0.9');

DECLARE @var34 sysname;
SELECT @var34 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Pages]') AND [c].[name] = N'Title');
IF @var34 IS NOT NULL EXEC(N'ALTER TABLE [Pages] DROP CONSTRAINT [' + @var34 + '];');
ALTER TABLE [Pages] ALTER COLUMN [Title] nvarchar(500) NULL;

ALTER TABLE [Pages] ADD [UpdatedAt] datetime2 NULL;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260620081129_AddPageUpdatedAt', N'9.0.9');

ALTER TABLE [Books] ADD [SourceFilePath] nvarchar(max) NULL;

ALTER TABLE [Books] ADD [SourceFileType] nvarchar(max) NULL;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260622100556_AddBookSourceFile', N'9.0.9');

CREATE TABLE [MarcRecords] (
    [Id] nvarchar(450) NOT NULL,
    [BookId] nvarchar(450) NOT NULL,
    [Tag] nvarchar(10) NOT NULL,
    [Indicator1] nvarchar(1) NULL,
    [Indicator2] nvarchar(1) NULL,
    [SortOrder] int NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_MarcRecords] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_MarcRecords_Books_BookId] FOREIGN KEY ([BookId]) REFERENCES [Books] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [MarcSubfields] (
    [Id] nvarchar(450) NOT NULL,
    [MarcRecordId] nvarchar(450) NOT NULL,
    [Code] nvarchar(1) NOT NULL,
    [Value] nvarchar(max) NOT NULL,
    [SortOrder] int NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_MarcSubfields] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_MarcSubfields_MarcRecords_MarcRecordId] FOREIGN KEY ([MarcRecordId]) REFERENCES [MarcRecords] ([Id]) ON DELETE CASCADE
);

CREATE INDEX [IX_MarcRecords_BookId] ON [MarcRecords] ([BookId]);

CREATE INDEX [IX_MarcRecords_Tag] ON [MarcRecords] ([Tag]);

CREATE INDEX [IX_MarcSubfields_Code] ON [MarcSubfields] ([Code]);

CREATE INDEX [IX_MarcSubfields_MarcRecordId] ON [MarcSubfields] ([MarcRecordId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260623084807_AddMarc21System', N'9.0.9');

DECLARE @var35 sysname;
SELECT @var35 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Books]') AND [c].[name] = N'ThesisInfo');
IF @var35 IS NOT NULL EXEC(N'ALTER TABLE [Books] DROP CONSTRAINT [' + @var35 + '];');
ALTER TABLE [Books] DROP COLUMN [ThesisInfo];

DECLARE @var36 sysname;
SELECT @var36 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Books]') AND [c].[name] = N'Vip');
IF @var36 IS NOT NULL EXEC(N'ALTER TABLE [Books] DROP CONSTRAINT [' + @var36 + '];');
ALTER TABLE [Books] DROP COLUMN [Vip];

DECLARE @var37 sysname;
SELECT @var37 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Users]') AND [c].[name] = N'PasswordHash');
IF @var37 IS NOT NULL EXEC(N'ALTER TABLE [Users] DROP CONSTRAINT [' + @var37 + '];');
ALTER TABLE [Users] ALTER COLUMN [PasswordHash] nvarchar(255) NULL;

DECLARE @var38 sysname;
SELECT @var38 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Users]') AND [c].[name] = N'Avatar');
IF @var38 IS NOT NULL EXEC(N'ALTER TABLE [Users] DROP CONSTRAINT [' + @var38 + '];');
ALTER TABLE [Users] ALTER COLUMN [Avatar] nvarchar(255) NULL;

ALTER TABLE [Users] ADD [CreatedBy] nvarchar(100) NULL;

ALTER TABLE [Users] ADD [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit);

ALTER TABLE [Users] ADD [LastLoginAt] datetime2 NULL;

ALTER TABLE [Users] ADD [LastLoginIp] nvarchar(100) NULL;

ALTER TABLE [Users] ADD [MustChangePassword] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [Users] ADD [PasswordChangedAt] datetime2 NULL;

ALTER TABLE [Users] ADD [UpdatedBy] nvarchar(100) NULL;

CREATE TABLE [AdminLoginLogs] (
    [Id] bigint NOT NULL IDENTITY,
    [Email] nvarchar(100) NULL,
    [Result] nvarchar(50) NULL,
    [Message] nvarchar(500) NULL,
    [IpAddress] nvarchar(100) NULL,
    [UserAgent] nvarchar(500) NULL,
    [LoginTime] datetime2 NOT NULL,
    CONSTRAINT [PK_AdminLoginLogs] PRIMARY KEY ([Id])
);

CREATE INDEX [IX_MarcSubfields_MarcRecordId_SortOrder] ON [MarcSubfields] ([MarcRecordId], [SortOrder]);

CREATE INDEX [IX_MarcRecords_BookId_SortOrder] ON [MarcRecords] ([BookId], [SortOrder]);

CREATE INDEX [IX_AdminLoginLogs_Email] ON [AdminLoginLogs] ([Email]);

CREATE INDEX [IX_AdminLoginLogs_Email_LoginTime] ON [AdminLoginLogs] ([Email], [LoginTime]);

CREATE INDEX [IX_AdminLoginLogs_LoginTime] ON [AdminLoginLogs] ([LoginTime]);

CREATE INDEX [IX_AdminLoginLogs_Result] ON [AdminLoginLogs] ([Result]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260914022157_AddUserSecurityFields', N'9.0.9');

ALTER TABLE [UserBookReads] ADD [ReadingFormat] nvarchar(max) NOT NULL DEFAULT N'';

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260915095805_AddReadingFormatToUserBookRead', N'9.0.9');

DROP INDEX [IX_Subjects_Name] ON [Subjects];

DROP INDEX [IX_MarcSubfields_Code] ON [MarcSubfields];

DECLARE @var39 sysname;
SELECT @var39 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Categories]') AND [c].[name] = N'Name');
IF @var39 IS NOT NULL EXEC(N'ALTER TABLE [Categories] DROP CONSTRAINT [' + @var39 + '];');
ALTER TABLE [Categories] ALTER COLUMN [Name] nvarchar(255) NOT NULL;

CREATE UNIQUE INDEX [IX_Subjects_Name] ON [Subjects] ([Name]) WHERE [IsDeleted] = 0;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260922102145_FixSubjectSoftDeleteUniqueIndex', N'9.0.9');

CREATE TABLE [ForumReports] (
    [Id] nvarchar(450) NOT NULL,
    [PostId] nvarchar(450) NOT NULL,
    [ReporterUserId] nvarchar(450) NOT NULL,
    [Reason] nvarchar(100) NOT NULL,
    [Description] nvarchar(1000) NULL,
    [Status] int NOT NULL,
    [ProcessedBy] nvarchar(max) NULL,
    [ProcessedAt] datetime2 NULL,
    [ProcessNote] nvarchar(1000) NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_ForumReports] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ForumReports_ForumPosts_PostId] FOREIGN KEY ([PostId]) REFERENCES [ForumPosts] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_ForumReports_Users_ReporterUserId] FOREIGN KEY ([ReporterUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);

CREATE INDEX [IX_ForumReports_PostId] ON [ForumReports] ([PostId]);

CREATE UNIQUE INDEX [IX_ForumReports_PostId_ReporterUserId] ON [ForumReports] ([PostId], [ReporterUserId]);

CREATE INDEX [IX_ForumReports_ReporterUserId] ON [ForumReports] ([ReporterUserId]);

CREATE INDEX [IX_ForumReports_Status_CreatedAt] ON [ForumReports] ([Status], [CreatedAt]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260923043011_AddForumPostAndReport', N'9.0.9');

ALTER TABLE [Notifications] ADD [BatchId] nvarchar(100) NULL;

ALTER TABLE [Notifications] ADD [RecipientType] nvarchar(20) NULL;

UPDATE [Notifications]
SET [BatchId] = CONVERT(nvarchar(100), [Id])
WHERE [BatchId] IS NULL OR [BatchId] = '';

UPDATE [Notifications]
SET [RecipientType] = N'reader'
WHERE [RecipientType] IS NULL OR [RecipientType] = '';

DECLARE @var40 sysname;
SELECT @var40 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Notifications]') AND [c].[name] = N'BatchId');
IF @var40 IS NOT NULL EXEC(N'ALTER TABLE [Notifications] DROP CONSTRAINT [' + @var40 + '];');
ALTER TABLE [Notifications] ALTER COLUMN [BatchId] nvarchar(100) NOT NULL;

DECLARE @var41 sysname;
SELECT @var41 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Notifications]') AND [c].[name] = N'RecipientType');
IF @var41 IS NOT NULL EXEC(N'ALTER TABLE [Notifications] DROP CONSTRAINT [' + @var41 + '];');
ALTER TABLE [Notifications] ALTER COLUMN [RecipientType] nvarchar(20) NOT NULL;

CREATE INDEX [IX_Notifications_BatchId] ON [Notifications] ([BatchId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260923083422_AddNotificationBatchAndRecipientType', N'9.0.9');

CREATE TABLE [BookAuthors] (
    [BookId] nvarchar(450) NOT NULL,
    [AuthorId] nvarchar(450) NOT NULL,
    CONSTRAINT [PK_BookAuthors] PRIMARY KEY ([BookId], [AuthorId]),
    CONSTRAINT [FK_BookAuthors_Authors_AuthorId] FOREIGN KEY ([AuthorId]) REFERENCES [Authors] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_BookAuthors_Books_BookId] FOREIGN KEY ([BookId]) REFERENCES [Books] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [BookCategories] (
    [BookId] nvarchar(450) NOT NULL,
    [CategoryId] nvarchar(450) NOT NULL,
    CONSTRAINT [PK_BookCategories] PRIMARY KEY ([BookId], [CategoryId]),
    CONSTRAINT [FK_BookCategories_Books_BookId] FOREIGN KEY ([BookId]) REFERENCES [Books] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_BookCategories_Categories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [Categories] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [BookPublishers] (
    [BookId] nvarchar(450) NOT NULL,
    [PublisherId] nvarchar(450) NOT NULL,
    CONSTRAINT [PK_BookPublishers] PRIMARY KEY ([BookId], [PublisherId]),
    CONSTRAINT [FK_BookPublishers_Books_BookId] FOREIGN KEY ([BookId]) REFERENCES [Books] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_BookPublishers_Publishers_PublisherId] FOREIGN KEY ([PublisherId]) REFERENCES [Publishers] ([Id]) ON DELETE NO ACTION
);

CREATE INDEX [IX_BookAuthors_AuthorId] ON [BookAuthors] ([AuthorId]);

CREATE INDEX [IX_BookCategories_CategoryId] ON [BookCategories] ([CategoryId]);

CREATE INDEX [IX_BookPublishers_PublisherId] ON [BookPublishers] ([PublisherId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261003045227_AddBookAuthorCategoryPublisherRelations', N'9.0.9');

DECLARE @var42 sysname;
SELECT @var42 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Users]') AND [c].[name] = N'Email');
IF @var42 IS NOT NULL EXEC(N'ALTER TABLE [Users] DROP CONSTRAINT [' + @var42 + '];');
ALTER TABLE [Users] ALTER COLUMN [Email] nvarchar(255) NULL;

DECLARE @var43 sysname;
SELECT @var43 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Users]') AND [c].[name] = N'ApprovedBy');
IF @var43 IS NOT NULL EXEC(N'ALTER TABLE [Users] DROP CONSTRAINT [' + @var43 + '];');
ALTER TABLE [Users] ALTER COLUMN [ApprovedBy] nvarchar(100) NULL;

CREATE TABLE [Permissions] (
    [Id] nvarchar(450) NOT NULL,
    [Code] nvarchar(100) NOT NULL,
    [Name] nvarchar(150) NOT NULL,
    [Group] nvarchar(50) NOT NULL,
    [Description] nvarchar(500) NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Permissions] PRIMARY KEY ([Id])
);

CREATE TABLE [Roles] (
    [Id] nvarchar(450) NOT NULL,
    [Code] nvarchar(50) NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [Description] nvarchar(500) NULL,
    [IsSystem] bit NOT NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NULL,
    CONSTRAINT [PK_Roles] PRIMARY KEY ([Id])
);

CREATE TABLE [UserPermissions] (
    [UserId] nvarchar(450) NOT NULL,
    [PermissionId] nvarchar(450) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [CreatedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_UserPermissions] PRIMARY KEY ([UserId], [PermissionId]),
    CONSTRAINT [FK_UserPermissions_Permissions_PermissionId] FOREIGN KEY ([PermissionId]) REFERENCES [Permissions] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_UserPermissions_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [RolePermissions] (
    [RoleId] nvarchar(450) NOT NULL,
    [PermissionId] nvarchar(450) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_RolePermissions] PRIMARY KEY ([RoleId], [PermissionId]),
    CONSTRAINT [FK_RolePermissions_Permissions_PermissionId] FOREIGN KEY ([PermissionId]) REFERENCES [Permissions] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_RolePermissions_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [UserRoles] (
    [UserId] nvarchar(450) NOT NULL,
    [RoleId] nvarchar(450) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [CreatedBy] nvarchar(max) NULL,
    CONSTRAINT [PK_UserRoles] PRIMARY KEY ([UserId], [RoleId]),
    CONSTRAINT [FK_UserRoles_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_UserRoles_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
);

CREATE UNIQUE INDEX [IX_Permissions_Code] ON [Permissions] ([Code]);

CREATE INDEX [IX_RolePermissions_PermissionId] ON [RolePermissions] ([PermissionId]);

CREATE UNIQUE INDEX [IX_Roles_Code] ON [Roles] ([Code]);

CREATE INDEX [IX_UserPermissions_PermissionId] ON [UserPermissions] ([PermissionId]);

CREATE INDEX [IX_UserRoles_RoleId] ON [UserRoles] ([RoleId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261005085231_AddRbacPermissions', N'9.0.9');

CREATE TABLE [NewsCategories] (
    [Id] nvarchar(36) NOT NULL,
    [Name] nvarchar(255) NOT NULL,
    [Slug] nvarchar(300) NOT NULL,
    [Description] nvarchar(1000) NULL,
    [SortOrder] int NOT NULL,
    [IsActive] bit NOT NULL,
    [IsDeleted] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NULL,
    [DeletedAt] datetime2 NULL,
    CONSTRAINT [PK_NewsCategories] PRIMARY KEY ([Id])
);

CREATE TABLE [NewsArticles] (
    [Id] nvarchar(36) NOT NULL,
    [Title] nvarchar(300) NOT NULL,
    [Slug] nvarchar(350) NOT NULL,
    [Summary] nvarchar(1000) NULL,
    [Content] nvarchar(max) NOT NULL,
    [ThumbnailUrl] nvarchar(1000) NULL,
    [CategoryId] nvarchar(36) NOT NULL,
    [Status] nvarchar(20) NOT NULL,
    [IsFeatured] bit NOT NULL,
    [AuthorId] nvarchar(450) NULL,
    [PublishedBy] nvarchar(450) NULL,
    [PublishedAt] datetime2 NULL,
    [ViewCount] bigint NOT NULL,
    [MetaTitle] nvarchar(300) NULL,
    [MetaDescription] nvarchar(500) NULL,
    [IsDeleted] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NULL,
    [DeletedAt] datetime2 NULL,
    CONSTRAINT [PK_NewsArticles] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_NewsArticles_NewsCategories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [NewsCategories] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_NewsArticles_Users_AuthorId] FOREIGN KEY ([AuthorId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_NewsArticles_Users_PublishedBy] FOREIGN KEY ([PublishedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);

CREATE INDEX [IX_NewsArticles_AuthorId] ON [NewsArticles] ([AuthorId]);

CREATE INDEX [IX_NewsArticles_CategoryId_Status_IsDeleted] ON [NewsArticles] ([CategoryId], [Status], [IsDeleted]);

CREATE INDEX [IX_NewsArticles_IsFeatured_Status_IsDeleted] ON [NewsArticles] ([IsFeatured], [Status], [IsDeleted]);

CREATE INDEX [IX_NewsArticles_PublishedBy] ON [NewsArticles] ([PublishedBy]);

CREATE UNIQUE INDEX [IX_NewsArticles_Slug] ON [NewsArticles] ([Slug]);

CREATE INDEX [IX_NewsArticles_Status_IsDeleted_PublishedAt] ON [NewsArticles] ([Status], [IsDeleted], [PublishedAt]);

CREATE INDEX [IX_NewsCategories_IsDeleted_IsActive_SortOrder] ON [NewsCategories] ([IsDeleted], [IsActive], [SortOrder]);

CREATE UNIQUE INDEX [IX_NewsCategories_Slug] ON [NewsCategories] ([Slug]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261012084946_AddNewsModule', N'9.0.9');

CREATE TABLE [SiteConfigurations] (
    [Id] int NOT NULL IDENTITY,
    [Key] nvarchar(100) NOT NULL,
    [ValueJson] nvarchar(max) NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    [UpdatedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_SiteConfigurations] PRIMARY KEY ([Id])
);

CREATE UNIQUE INDEX [IX_SiteConfigurations_Key] ON [SiteConfigurations] ([Key]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261016084728_AddSiteConfigurations', N'9.0.9');

CREATE TABLE [SitePages] (
    [Id] int NOT NULL IDENTITY,
    [Title] nvarchar(200) NOT NULL,
    [Slug] nvarchar(200) NOT NULL,
    [Summary] nvarchar(1000) NULL,
    [Content] nvarchar(max) NOT NULL,
    [MetaTitle] nvarchar(300) NULL,
    [MetaDescription] nvarchar(1000) NULL,
    [IsPublished] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    [PublishedAt] datetime2 NULL,
    [CreatedBy] nvarchar(450) NULL,
    [UpdatedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_SitePages] PRIMARY KEY ([Id])
);

CREATE UNIQUE INDEX [IX_SitePages_Slug] ON [SitePages] ([Slug]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261016111059_AddSitePages', N'9.0.9');

ALTER TABLE [Books] ADD [IsPageLimitEnabled] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [Books] ADD [MaxReadablePages] int NULL;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261021033954_AddBookPageLimit', N'9.0.9');

CREATE TABLE [BannedWords] (
    [Id] int NOT NULL IDENTITY,
    [Word] nvarchar(200) NOT NULL,
    [NormalizedWord] nvarchar(200) NOT NULL,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [CreatedAt] datetime2 NOT NULL,
    [CreatedBy] nvarchar(450) NULL,
    [UpdatedAt] datetime2 NULL,
    [UpdatedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_BannedWords] PRIMARY KEY ([Id])
);

CREATE INDEX [IX_BannedWords_IsActive] ON [BannedWords] ([IsActive]);

CREATE INDEX [IX_BannedWords_NormalizedWord] ON [BannedWords] ([NormalizedWord]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261022075850_AddBannedWords', N'9.0.9');

ALTER TABLE [Users] ADD [IsMfaEnabled] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [Users] ADD [MfaEnabledAt] datetime2 NULL;

ALTER TABLE [Users] ADD [MfaLastUsedTimeStep] bigint NULL;

ALTER TABLE [Users] ADD [MfaPendingSecretProtected] nvarchar(2048) NULL;

ALTER TABLE [Users] ADD [MfaSecretProtected] nvarchar(2048) NULL;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261102042300_AddAdminMfaFields', N'9.0.9');

ALTER TABLE [Users] ADD [MfaPendingExpiresAt] datetime2 NULL;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261102084512_AddMfaPendingExpiresAt', N'9.0.9');

CREATE TABLE [UserMfaRecoveryCodes] (
    [Id] int NOT NULL IDENTITY,
    [UserId] nvarchar(450) NOT NULL,
    [CodeHash] nvarchar(64) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UsedAt] datetime2 NULL,
    CONSTRAINT [PK_UserMfaRecoveryCodes] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_UserMfaRecoveryCodes_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
);

CREATE UNIQUE INDEX [IX_UserMfaRecoveryCodes_UserId_CodeHash] ON [UserMfaRecoveryCodes] ([UserId], [CodeHash]);

CREATE INDEX [IX_UserMfaRecoveryCodes_UserId_UsedAt] ON [UserMfaRecoveryCodes] ([UserId], [UsedAt]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261104080734_AddUserMfaRecoveryCodes', N'9.0.9');

CREATE TABLE [ActivityLogs] (
    [Id] bigint NOT NULL IDENTITY,
    [UserId] nvarchar(450) NULL,
    [UserName] nvarchar(255) NULL,
    [FullName] nvarchar(200) NULL,
    [UserRole] nvarchar(50) NULL,
    [UserType] nvarchar(50) NULL,
    [Action] nvarchar(100) NOT NULL,
    [Module] nvarchar(100) NOT NULL,
    [Description] nvarchar(1000) NULL,
    [EntityType] nvarchar(100) NULL,
    [EntityId] nvarchar(450) NULL,
    [EntityName] nvarchar(255) NULL,
    [OldValues] nvarchar(max) NULL,
    [NewValues] nvarchar(max) NULL,
    [IpAddress] nvarchar(100) NULL,
    [UserAgent] nvarchar(500) NULL,
    [RequestPath] nvarchar(500) NULL,
    [HttpMethod] nvarchar(10) NULL,
    [IsSuccess] bit NOT NULL DEFAULT CAST(1 AS bit),
    [ErrorMessage] nvarchar(1000) NULL,
    [CorrelationId] nvarchar(100) NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_ActivityLogs] PRIMARY KEY ([Id])
);

CREATE INDEX [IX_ActivityLogs_CorrelationId] ON [ActivityLogs] ([CorrelationId]);

CREATE INDEX [IX_ActivityLogs_CreatedAt] ON [ActivityLogs] ([CreatedAt]);

CREATE INDEX [IX_ActivityLogs_IsSuccess_CreatedAt] ON [ActivityLogs] ([IsSuccess], [CreatedAt]);

CREATE INDEX [IX_ActivityLogs_Module_CreatedAt] ON [ActivityLogs] ([Module], [CreatedAt]);

CREATE INDEX [IX_ActivityLogs_UserId_CreatedAt] ON [ActivityLogs] ([UserId], [CreatedAt]);

CREATE INDEX [IX_ActivityLogs_UserType_CreatedAt] ON [ActivityLogs] ([UserType], [CreatedAt]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261121090510_AddActivityLogs', N'9.0.9');

DROP INDEX [IX_Users_CitizenId] ON [Users];

DECLARE @var44 sysname;
SELECT @var44 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Users]') AND [c].[name] = N'CitizenIdImage');
IF @var44 IS NOT NULL EXEC(N'ALTER TABLE [Users] DROP CONSTRAINT [' + @var44 + '];');
ALTER TABLE [Users] ALTER COLUMN [CitizenIdImage] nvarchar(255) NULL;

DECLARE @var45 sysname;
SELECT @var45 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Users]') AND [c].[name] = N'CitizenId');
IF @var45 IS NOT NULL EXEC(N'ALTER TABLE [Users] DROP CONSTRAINT [' + @var45 + '];');
ALTER TABLE [Users] ALTER COLUMN [CitizenId] nvarchar(12) NULL;

CREATE UNIQUE INDEX [IX_Users_CitizenId] ON [Users] ([CitizenId]) WHERE [CitizenId] IS NOT NULL AND [CitizenId] <> '';

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261203074309_MakeCitizenIdOptional', N'9.0.9');

ALTER TABLE [Users] ADD [TermsAccepted] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [Users] ADD [TermsAcceptedAt] datetime2 NULL;

ALTER TABLE [Users] ADD [TermsVersion] nvarchar(20) NULL;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261203080109_AddUserTermsAcceptance', N'9.0.9');

CREATE TABLE [SystemErrorLogs] (
    [Id] bigint NOT NULL IDENTITY,
    [OccurredAt] datetime2 NOT NULL,
    [Level] nvarchar(20) NOT NULL,
    [Category] nvarchar(100) NOT NULL,
    [Source] nvarchar(200) NULL,
    [Message] nvarchar(2000) NOT NULL,
    [ExceptionType] nvarchar(300) NULL,
    [StackTrace] nvarchar(max) NULL,
    [RequestPath] nvarchar(500) NULL,
    [HttpMethod] nvarchar(20) NULL,
    [UserId] nvarchar(450) NULL,
    [UserName] nvarchar(150) NULL,
    [IpAddress] nvarchar(100) NULL,
    [CorrelationId] nvarchar(100) NULL,
    [IsResolved] bit NOT NULL DEFAULT CAST(0 AS bit),
    [ResolvedAt] datetime2 NULL,
    [ResolvedBy] nvarchar(450) NULL,
    [ResolutionNote] nvarchar(2000) NULL,
    CONSTRAINT [PK_SystemErrorLogs] PRIMARY KEY ([Id])
);

CREATE INDEX [IX_SystemErrorLogs_CorrelationId] ON [SystemErrorLogs] ([CorrelationId]);

CREATE INDEX [IX_SystemErrorLogs_IsResolved_OccurredAt] ON [SystemErrorLogs] ([IsResolved], [OccurredAt]);

CREATE INDEX [IX_SystemErrorLogs_Level_OccurredAt] ON [SystemErrorLogs] ([Level], [OccurredAt]);

CREATE INDEX [IX_SystemErrorLogs_OccurredAt] ON [SystemErrorLogs] ([OccurredAt]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261205094719_AddSystemErrorLogs', N'9.0.9');

CREATE TABLE [SystemUpdateLogs] (
    [Id] bigint NOT NULL IDENTITY,
    [Version] nvarchar(100) NOT NULL,
    [Title] nvarchar(250) NOT NULL,
    [Category] nvarchar(100) NOT NULL,
    [Description] nvarchar(max) NOT NULL,
    [ChangedItems] nvarchar(max) NULL,
    [DeployedAt] datetime2 NOT NULL,
    [DeployedBy] nvarchar(450) NULL,
    [DeployedByName] nvarchar(150) NULL,
    [Status] nvarchar(30) NOT NULL,
    [Notes] nvarchar(2000) NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_SystemUpdateLogs] PRIMARY KEY ([Id])
);

CREATE INDEX [IX_SystemUpdateLogs_Category_DeployedAt] ON [SystemUpdateLogs] ([Category], [DeployedAt]);

CREATE INDEX [IX_SystemUpdateLogs_DeployedAt] ON [SystemUpdateLogs] ([DeployedAt]);

CREATE INDEX [IX_SystemUpdateLogs_Status_DeployedAt] ON [SystemUpdateLogs] ([Status], [DeployedAt]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261205154509_AddSystemUpdateLogs', N'9.0.9');

ALTER TABLE [Books] ADD [IsConcurrentReadLimitEnabled] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [Books] ADD [MaxConcurrentReaders] int NULL;

ALTER TABLE [Books] ADD [OtherTitleInformation] nvarchar(1000) NULL;

ALTER TABLE [Books] ADD [SeriesTitle] nvarchar(500) NULL;

ALTER TABLE [Books] ADD [ShelfLocation] nvarchar(255) NULL;

ALTER TABLE [Books] ADD [VolumeNumber] nvarchar(100) NULL;

ALTER TABLE [Books] ADD [VolumeTitle] nvarchar(500) NULL;

CREATE TABLE [BookReadingSlots] (
    [Id] bigint NOT NULL IDENTITY,
    [Code] nvarchar(100) NOT NULL,
    [BookId] nvarchar(450) NOT NULL,
    [IsOccupied] bit NOT NULL DEFAULT CAST(0 AS bit),
    [UserId] nvarchar(450) NULL,
    [AssignedAt] datetime2 NULL,
    [ReleasedAt] datetime2 NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NULL,
    CONSTRAINT [PK_BookReadingSlots] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_BookReadingSlots_Books_BookId] FOREIGN KEY ([BookId]) REFERENCES [Books] ([Id]) ON DELETE CASCADE
);

CREATE INDEX [IX_BookReadingSlots_BookId_IsOccupied] ON [BookReadingSlots] ([BookId], [IsOccupied]);

CREATE UNIQUE INDEX [IX_BookReadingSlots_Code] ON [BookReadingSlots] ([Code]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261207082929_AddBookReadingSlots', N'9.0.9');

ALTER TABLE [Books] ADD [ReadingDurationDays] int NULL;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261207085522_AddBookReadingDurationDays', N'9.0.9');

ALTER TABLE [BookReadingSlots] ADD [UserBookReadId] uniqueidentifier NULL;

CREATE INDEX [IX_BookReadingSlots_UserBookReadId] ON [BookReadingSlots] ([UserBookReadId]);

ALTER TABLE [BookReadingSlots] ADD CONSTRAINT [FK_BookReadingSlots_UserBookReads_UserBookReadId] FOREIGN KEY ([UserBookReadId]) REFERENCES [UserBookReads] ([Id]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261208103002_AddUserBookReadIdToBookReadingSlot', N'9.0.9');

ALTER TABLE [BookBorrows] DROP CONSTRAINT [FK_BookBorrows_Users_UserId1];

DROP INDEX [IX_BookBorrows_UserId1] ON [BookBorrows];

DECLARE @var46 sysname;
SELECT @var46 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[BookBorrows]') AND [c].[name] = N'UserId1');
IF @var46 IS NOT NULL EXEC(N'ALTER TABLE [BookBorrows] DROP CONSTRAINT [' + @var46 + '];');
ALTER TABLE [BookBorrows] DROP COLUMN [UserId1];

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261208111010_FixPendingModelChanges', N'9.0.9');

ALTER TABLE [ReadingHistories] DROP CONSTRAINT [FK_ReadingHistories_Books_BookId];

ALTER TABLE [ReadingHistories] DROP CONSTRAINT [FK_ReadingHistories_Users_UserId];

DROP INDEX [IX_ReadingHistories_UserId] ON [ReadingHistories];

DROP INDEX [IX_BookReadingSlots_UserBookReadId] ON [BookReadingSlots];

ALTER TABLE [Users] ADD [RecoveryCodeHash] nvarchar(255) NULL;

ALTER TABLE [Users] ADD [RecoveryCodeUpdatedAt] datetime2 NULL;

DECLARE @var47 sysname;
SELECT @var47 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ReadingHistories]') AND [c].[name] = N'LastPage');
IF @var47 IS NOT NULL EXEC(N'ALTER TABLE [ReadingHistories] DROP CONSTRAINT [' + @var47 + '];');
ALTER TABLE [ReadingHistories] ADD DEFAULT 1 FOR [LastPage];

DECLARE @var48 sysname;
SELECT @var48 = [d].[name]
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ReadingHistories]') AND [c].[name] = N'Id');
IF @var48 IS NOT NULL EXEC(N'ALTER TABLE [ReadingHistories] DROP CONSTRAINT [' + @var48 + '];');
ALTER TABLE [ReadingHistories] ALTER COLUMN [Id] nvarchar(36) NOT NULL;

CREATE INDEX [IX_ReadingHistories_StartedAt] ON [ReadingHistories] ([StartedAt]);

CREATE INDEX [IX_ReadingHistories_User_Book_StartedAt] ON [ReadingHistories] ([UserId], [BookId], [StartedAt]);

CREATE UNIQUE INDEX [IX_BookReadingSlots_UserBookReadId] ON [BookReadingSlots] ([UserBookReadId]) WHERE [UserBookReadId] IS NOT NULL;

ALTER TABLE [ReadingHistories] ADD CONSTRAINT [FK_ReadingHistories_Books_BookId] FOREIGN KEY ([BookId]) REFERENCES [Books] ([Id]) ON DELETE NO ACTION;

ALTER TABLE [ReadingHistories] ADD CONSTRAINT [FK_ReadingHistories_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261210064703_AddUserRecoveryCode', N'9.0.9');

COMMIT;
GO

