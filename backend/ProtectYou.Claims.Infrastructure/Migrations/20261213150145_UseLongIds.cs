using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProtectYou.Claims.Infrastructure.Migrations;

public partial class UseLongIds : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            SELECT Id AS OldId, ROW_NUMBER() OVER (ORDER BY Id) AS NewId
            INTO #ClaimIdMap
            FROM dbo.Claims;

            SELECT * INTO #ClaimantStage FROM dbo.Claimant;
            SELECT * INTO #PolicyStage FROM dbo.Policies;
            SELECT map.NewId AS Id, claim.Number, claim.PolicyId, claim.Title, claim.Description, claim.Repairer,
                   claim.IncidentDate, claim.Status, claim.Priority, claim.ClaimedAmount, claim.ApprovedAmount,
                   claim.PaidAmount, claim.CreatedAt, claim.UpdatedAt
            INTO #ClaimStage
            FROM dbo.Claims claim
            INNER JOIN #ClaimIdMap map ON map.OldId = claim.Id;
            SELECT item.Id, map.NewId AS ClaimId, item.Kind, item.Title, item.Remarks, item.FromStatus, item.ToStatus,
                   item.Amount, item.ChangedBy, item.ChangedAt
            INTO #HistoryStage
            FROM dbo.History item
            INNER JOIN #ClaimIdMap map ON map.OldId = item.ClaimId;
            SELECT item.Id, map.NewId AS ClaimId, item.Name, item.ContentType, item.Contents, item.SizeBytes, item.UploadedAt
            INTO #DocumentStage
            FROM dbo.Documents item
            INNER JOIN #ClaimIdMap map ON map.OldId = item.ClaimId;
            SELECT item.Id, map.NewId AS ClaimId, item.Recipient, item.Subject, item.Body, item.CreatedAt
            INTO #MessageStage
            FROM dbo.Messages item
            INNER JOIN #ClaimIdMap map ON map.OldId = item.ClaimId;

            ALTER TABLE dbo.Documents DROP CONSTRAINT FK_Documents_Claims_ClaimId;
            ALTER TABLE dbo.History DROP CONSTRAINT FK_History_Claims_ClaimId;
            ALTER TABLE dbo.Messages DROP CONSTRAINT FK_Messages_Claims_ClaimId;
            ALTER TABLE dbo.Claims DROP CONSTRAINT FK_Claims_Policies_PolicyId;
            ALTER TABLE dbo.Policies DROP CONSTRAINT FK_Policies_Claimant_ClaimantId;

            DROP TABLE dbo.Documents;
            DROP TABLE dbo.History;
            DROP TABLE dbo.Messages;
            DROP TABLE dbo.Claims;
            DROP TABLE dbo.Policies;
            DROP TABLE dbo.Claimant;

            CREATE TABLE dbo.Claimant (
                Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Claimant PRIMARY KEY,
                FullName nvarchar(120) NOT NULL,
                Email nvarchar(254) NOT NULL,
                Phone nvarchar(32) NOT NULL
            );
            SET IDENTITY_INSERT dbo.Claimant ON;
            INSERT INTO dbo.Claimant (Id, FullName, Email, Phone)
            SELECT Id, FullName, Email, Phone FROM #ClaimantStage;
            SET IDENTITY_INSERT dbo.Claimant OFF;

            CREATE TABLE dbo.Policies (
                Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Policies PRIMARY KEY,
                Number nvarchar(30) NOT NULL,
                ClaimantId bigint NOT NULL,
                MarketCode nchar(2) NOT NULL,
                Type nvarchar(16) NOT NULL,
                EffectiveDate date NOT NULL,
                ExpiryDate date NOT NULL,
                CoverageLimit decimal(18,2) NOT NULL
            );
            SET IDENTITY_INSERT dbo.Policies ON;
            INSERT INTO dbo.Policies (Id, Number, ClaimantId, MarketCode, Type, EffectiveDate, ExpiryDate, CoverageLimit)
            SELECT Id, Number, ClaimantId, MarketCode, Type, EffectiveDate, ExpiryDate, CoverageLimit FROM #PolicyStage;
            SET IDENTITY_INSERT dbo.Policies OFF;

            CREATE TABLE dbo.Claims (
                Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Claims PRIMARY KEY,
                Number nvarchar(30) NOT NULL,
                PolicyId bigint NOT NULL,
                Title nvarchar(120) NOT NULL,
                Description nvarchar(2500) NOT NULL,
                Repairer nvarchar(120) NULL,
                IncidentDate date NOT NULL,
                Status nvarchar(24) NOT NULL,
                Priority nvarchar(12) NOT NULL,
                ClaimedAmount decimal(18,2) NOT NULL,
                ApprovedAmount decimal(18,2) NOT NULL,
                PaidAmount decimal(18,2) NOT NULL,
                CreatedAt datetimeoffset NOT NULL,
                UpdatedAt datetimeoffset NOT NULL,
                RowVersion rowversion NOT NULL,
                CONSTRAINT CK_Claims_Amounts CHECK
                    (ClaimedAmount > 0 AND ApprovedAmount >= 0 AND ApprovedAmount <= ClaimedAmount
                     AND PaidAmount >= 0 AND PaidAmount <= ApprovedAmount)
            );
            SET IDENTITY_INSERT dbo.Claims ON;
            INSERT INTO dbo.Claims
                (Id, Number, PolicyId, Title, Description, Repairer, IncidentDate, Status, Priority,
                 ClaimedAmount, ApprovedAmount, PaidAmount, CreatedAt, UpdatedAt)
            SELECT Id, Number, PolicyId, Title, Description, Repairer, IncidentDate, Status, Priority,
                   ClaimedAmount, ApprovedAmount, PaidAmount, CreatedAt, UpdatedAt
            FROM #ClaimStage;
            SET IDENTITY_INSERT dbo.Claims OFF;

            CREATE TABLE dbo.Documents (
                Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Documents PRIMARY KEY,
                ClaimId bigint NOT NULL,
                Name nvarchar(160) NOT NULL,
                ContentType nvarchar(64) NOT NULL,
                Contents varbinary(max) NOT NULL,
                SizeBytes int NOT NULL,
                UploadedAt datetimeoffset NOT NULL
            );
            SET IDENTITY_INSERT dbo.Documents ON;
            INSERT INTO dbo.Documents (Id, ClaimId, Name, ContentType, Contents, SizeBytes, UploadedAt)
            SELECT Id, ClaimId, Name, ContentType, Contents, SizeBytes, UploadedAt FROM #DocumentStage;
            SET IDENTITY_INSERT dbo.Documents OFF;

            CREATE TABLE dbo.History (
                Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_History PRIMARY KEY,
                ClaimId bigint NOT NULL,
                Kind nvarchar(20) NOT NULL,
                Title nvarchar(100) NOT NULL,
                Remarks nvarchar(1000) NULL,
                FromStatus nvarchar(24) NULL,
                ToStatus nvarchar(24) NULL,
                Amount decimal(18,2) NULL,
                ChangedBy nvarchar(120) NOT NULL,
                ChangedAt datetimeoffset NOT NULL
            );
            SET IDENTITY_INSERT dbo.History ON;
            INSERT INTO dbo.History
                (Id, ClaimId, Kind, Title, Remarks, FromStatus, ToStatus, Amount, ChangedBy, ChangedAt)
            SELECT Id, ClaimId, Kind, Title, Remarks, FromStatus, ToStatus, Amount, ChangedBy, ChangedAt
            FROM #HistoryStage;
            SET IDENTITY_INSERT dbo.History OFF;

            CREATE TABLE dbo.Messages (
                Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Messages PRIMARY KEY,
                ClaimId bigint NOT NULL,
                Recipient nvarchar(120) NOT NULL,
                Subject nvarchar(120) NOT NULL,
                Body nvarchar(2000) NOT NULL,
                CreatedAt datetimeoffset NOT NULL
            );
            SET IDENTITY_INSERT dbo.Messages ON;
            INSERT INTO dbo.Messages (Id, ClaimId, Recipient, Subject, Body, CreatedAt)
            SELECT Id, ClaimId, Recipient, Subject, Body, CreatedAt FROM #MessageStage;
            SET IDENTITY_INSERT dbo.Messages OFF;

            CREATE UNIQUE INDEX IX_Policies_Number ON dbo.Policies (Number);
            CREATE INDEX IX_Policies_ClaimantId ON dbo.Policies (ClaimantId);
            CREATE UNIQUE INDEX IX_Claims_Number ON dbo.Claims (Number);
            CREATE INDEX IX_Claims_PolicyId ON dbo.Claims (PolicyId);
            CREATE INDEX IX_Claims_UpdatedAt ON dbo.Claims (UpdatedAt);
            CREATE INDEX IX_Documents_ClaimId ON dbo.Documents (ClaimId);
            CREATE INDEX IX_History_ClaimId_Id ON dbo.History (ClaimId, Id);
            CREATE INDEX IX_Messages_ClaimId ON dbo.Messages (ClaimId);

            ALTER TABLE dbo.Policies ADD CONSTRAINT FK_Policies_Claimant_ClaimantId
                FOREIGN KEY (ClaimantId) REFERENCES dbo.Claimant (Id) ON DELETE NO ACTION;
            ALTER TABLE dbo.Claims ADD CONSTRAINT FK_Claims_Policies_PolicyId
                FOREIGN KEY (PolicyId) REFERENCES dbo.Policies (Id) ON DELETE NO ACTION;
            ALTER TABLE dbo.Documents ADD CONSTRAINT FK_Documents_Claims_ClaimId
                FOREIGN KEY (ClaimId) REFERENCES dbo.Claims (Id) ON DELETE CASCADE;
            ALTER TABLE dbo.History ADD CONSTRAINT FK_History_Claims_ClaimId
                FOREIGN KEY (ClaimId) REFERENCES dbo.Claims (Id) ON DELETE CASCADE;
            ALTER TABLE dbo.Messages ADD CONSTRAINT FK_Messages_Claims_ClaimId
                FOREIGN KEY (ClaimId) REFERENCES dbo.Claims (Id) ON DELETE CASCADE;
            """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            IF EXISTS (
                SELECT 1 FROM dbo.Claimant WHERE Id > 2147483647 OR Id < -2147483648
                UNION ALL SELECT 1 FROM dbo.Policies WHERE Id > 2147483647 OR Id < -2147483648
            )
                THROW 51000, 'Claimant or policy IDs exceed the range supported by the previous schema.', 1;

            SELECT Id AS OldId, NEWID() AS NewId
            INTO #ClaimIdMap
            FROM dbo.Claims;

            SELECT * INTO #ClaimantStage FROM dbo.Claimant;
            SELECT * INTO #PolicyStage FROM dbo.Policies;
            SELECT map.NewId AS Id, claim.Number, claim.PolicyId, claim.Title, claim.Description, claim.Repairer,
                   claim.IncidentDate, claim.Status, claim.Priority, claim.ClaimedAmount, claim.ApprovedAmount,
                   claim.PaidAmount, claim.CreatedAt, claim.UpdatedAt
            INTO #ClaimStage
            FROM dbo.Claims claim
            INNER JOIN #ClaimIdMap map ON map.OldId = claim.Id;
            SELECT item.Id, map.NewId AS ClaimId, item.Kind, item.Title, item.Remarks, item.FromStatus, item.ToStatus,
                   item.Amount, item.ChangedBy, item.ChangedAt
            INTO #HistoryStage
            FROM dbo.History item
            INNER JOIN #ClaimIdMap map ON map.OldId = item.ClaimId;
            SELECT item.Id, map.NewId AS ClaimId, item.Name, item.ContentType, item.Contents, item.SizeBytes, item.UploadedAt
            INTO #DocumentStage
            FROM dbo.Documents item
            INNER JOIN #ClaimIdMap map ON map.OldId = item.ClaimId;
            SELECT item.Id, map.NewId AS ClaimId, item.Recipient, item.Subject, item.Body, item.CreatedAt
            INTO #MessageStage
            FROM dbo.Messages item
            INNER JOIN #ClaimIdMap map ON map.OldId = item.ClaimId;

            ALTER TABLE dbo.Documents DROP CONSTRAINT FK_Documents_Claims_ClaimId;
            ALTER TABLE dbo.History DROP CONSTRAINT FK_History_Claims_ClaimId;
            ALTER TABLE dbo.Messages DROP CONSTRAINT FK_Messages_Claims_ClaimId;
            ALTER TABLE dbo.Claims DROP CONSTRAINT FK_Claims_Policies_PolicyId;
            ALTER TABLE dbo.Policies DROP CONSTRAINT FK_Policies_Claimant_ClaimantId;

            DROP TABLE dbo.Documents;
            DROP TABLE dbo.History;
            DROP TABLE dbo.Messages;
            DROP TABLE dbo.Claims;
            DROP TABLE dbo.Policies;
            DROP TABLE dbo.Claimant;

            CREATE TABLE dbo.Claimant (
                Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Claimant PRIMARY KEY,
                FullName nvarchar(120) NOT NULL,
                Email nvarchar(254) NOT NULL,
                Phone nvarchar(32) NOT NULL
            );
            SET IDENTITY_INSERT dbo.Claimant ON;
            INSERT INTO dbo.Claimant (Id, FullName, Email, Phone)
            SELECT CONVERT(int, Id), FullName, Email, Phone FROM #ClaimantStage;
            SET IDENTITY_INSERT dbo.Claimant OFF;

            CREATE TABLE dbo.Policies (
                Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Policies PRIMARY KEY,
                Number nvarchar(30) NOT NULL,
                ClaimantId int NOT NULL,
                MarketCode nchar(2) NOT NULL,
                Type nvarchar(16) NOT NULL,
                EffectiveDate date NOT NULL,
                ExpiryDate date NOT NULL,
                CoverageLimit decimal(18,2) NOT NULL
            );
            SET IDENTITY_INSERT dbo.Policies ON;
            INSERT INTO dbo.Policies (Id, Number, ClaimantId, MarketCode, Type, EffectiveDate, ExpiryDate, CoverageLimit)
            SELECT CONVERT(int, Id), Number, CONVERT(int, ClaimantId), MarketCode, Type, EffectiveDate, ExpiryDate,
                   CoverageLimit
            FROM #PolicyStage;
            SET IDENTITY_INSERT dbo.Policies OFF;

            CREATE TABLE dbo.Claims (
                Id uniqueidentifier NOT NULL CONSTRAINT PK_Claims PRIMARY KEY,
                Number nvarchar(30) NOT NULL,
                PolicyId int NOT NULL,
                Title nvarchar(120) NOT NULL,
                Description nvarchar(2500) NOT NULL,
                Repairer nvarchar(120) NULL,
                IncidentDate date NOT NULL,
                Status nvarchar(24) NOT NULL,
                Priority nvarchar(12) NOT NULL,
                ClaimedAmount decimal(18,2) NOT NULL,
                ApprovedAmount decimal(18,2) NOT NULL,
                PaidAmount decimal(18,2) NOT NULL,
                CreatedAt datetimeoffset NOT NULL,
                UpdatedAt datetimeoffset NOT NULL,
                RowVersion rowversion NOT NULL,
                CONSTRAINT CK_Claims_Amounts CHECK
                    (ClaimedAmount > 0 AND ApprovedAmount >= 0 AND ApprovedAmount <= ClaimedAmount
                     AND PaidAmount >= 0 AND PaidAmount <= ApprovedAmount)
            );
            INSERT INTO dbo.Claims
                (Id, Number, PolicyId, Title, Description, Repairer, IncidentDate, Status, Priority,
                 ClaimedAmount, ApprovedAmount, PaidAmount, CreatedAt, UpdatedAt)
            SELECT Id, Number, CONVERT(int, PolicyId), Title, Description, Repairer, IncidentDate, Status, Priority,
                   ClaimedAmount, ApprovedAmount, PaidAmount, CreatedAt, UpdatedAt
            FROM #ClaimStage;

            CREATE TABLE dbo.Documents (
                Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Documents PRIMARY KEY,
                ClaimId uniqueidentifier NOT NULL,
                Name nvarchar(160) NOT NULL,
                ContentType nvarchar(64) NOT NULL,
                Contents varbinary(max) NOT NULL,
                SizeBytes int NOT NULL,
                UploadedAt datetimeoffset NOT NULL
            );
            SET IDENTITY_INSERT dbo.Documents ON;
            INSERT INTO dbo.Documents (Id, ClaimId, Name, ContentType, Contents, SizeBytes, UploadedAt)
            SELECT Id, ClaimId, Name, ContentType, Contents, SizeBytes, UploadedAt FROM #DocumentStage;
            SET IDENTITY_INSERT dbo.Documents OFF;

            CREATE TABLE dbo.History (
                Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_History PRIMARY KEY,
                ClaimId uniqueidentifier NOT NULL,
                Kind nvarchar(20) NOT NULL,
                Title nvarchar(100) NOT NULL,
                Remarks nvarchar(1000) NULL,
                FromStatus nvarchar(24) NULL,
                ToStatus nvarchar(24) NULL,
                Amount decimal(18,2) NULL,
                ChangedBy nvarchar(120) NOT NULL,
                ChangedAt datetimeoffset NOT NULL
            );
            SET IDENTITY_INSERT dbo.History ON;
            INSERT INTO dbo.History
                (Id, ClaimId, Kind, Title, Remarks, FromStatus, ToStatus, Amount, ChangedBy, ChangedAt)
            SELECT Id, ClaimId, Kind, Title, Remarks, FromStatus, ToStatus, Amount, ChangedBy, ChangedAt
            FROM #HistoryStage;
            SET IDENTITY_INSERT dbo.History OFF;

            CREATE TABLE dbo.Messages (
                Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Messages PRIMARY KEY,
                ClaimId uniqueidentifier NOT NULL,
                Recipient nvarchar(120) NOT NULL,
                Subject nvarchar(120) NOT NULL,
                Body nvarchar(2000) NOT NULL,
                CreatedAt datetimeoffset NOT NULL
            );
            SET IDENTITY_INSERT dbo.Messages ON;
            INSERT INTO dbo.Messages (Id, ClaimId, Recipient, Subject, Body, CreatedAt)
            SELECT Id, ClaimId, Recipient, Subject, Body, CreatedAt FROM #MessageStage;
            SET IDENTITY_INSERT dbo.Messages OFF;

            CREATE UNIQUE INDEX IX_Policies_Number ON dbo.Policies (Number);
            CREATE INDEX IX_Policies_ClaimantId ON dbo.Policies (ClaimantId);
            CREATE UNIQUE INDEX IX_Claims_Number ON dbo.Claims (Number);
            CREATE INDEX IX_Claims_PolicyId ON dbo.Claims (PolicyId);
            CREATE INDEX IX_Claims_UpdatedAt_Id ON dbo.Claims (UpdatedAt, Id);
            CREATE INDEX IX_Documents_ClaimId ON dbo.Documents (ClaimId);
            CREATE INDEX IX_History_ClaimId_Id ON dbo.History (ClaimId, Id);
            CREATE INDEX IX_Messages_ClaimId ON dbo.Messages (ClaimId);

            ALTER TABLE dbo.Policies ADD CONSTRAINT FK_Policies_Claimant_ClaimantId
                FOREIGN KEY (ClaimantId) REFERENCES dbo.Claimant (Id) ON DELETE NO ACTION;
            ALTER TABLE dbo.Claims ADD CONSTRAINT FK_Claims_Policies_PolicyId
                FOREIGN KEY (PolicyId) REFERENCES dbo.Policies (Id) ON DELETE NO ACTION;
            ALTER TABLE dbo.Documents ADD CONSTRAINT FK_Documents_Claims_ClaimId
                FOREIGN KEY (ClaimId) REFERENCES dbo.Claims (Id) ON DELETE CASCADE;
            ALTER TABLE dbo.History ADD CONSTRAINT FK_History_Claims_ClaimId
                FOREIGN KEY (ClaimId) REFERENCES dbo.Claims (Id) ON DELETE CASCADE;
            ALTER TABLE dbo.Messages ADD CONSTRAINT FK_Messages_Claims_ClaimId
                FOREIGN KEY (ClaimId) REFERENCES dbo.Claims (Id) ON DELETE CASCADE;
            """);
}
