-- ============================================================
-- HOUSE88 AI SCHEMA & TABLES SCRIPT (AI.sql)
-- Hỗ trợ đầy đủ AI Bảo mật, AI Nghiệp vụ, AI Dự báo & Thông báo
-- ============================================================

CREATE SCHEMA IF NOT EXISTS ai;

-- 1. Bảng lưu trữ mô hình AI và chỉ số đánh giá (Model Registry)
CREATE TABLE IF NOT EXISTS ai."ModelRegistry" (
    "Id" BIGSERIAL PRIMARY KEY,
    "ModelName" VARCHAR(128) NOT NULL,
    "ModelVersion" VARCHAR(64) NOT NULL,
    "TaskName" VARCHAR(64) NOT NULL,
    "ArtifactUri" TEXT NOT NULL,
    "ArtifactSha256" VARCHAR(64) NOT NULL,
    "IsActive" BOOLEAN NOT NULL DEFAULT TRUE,
    "Metrics" JSONB NOT NULL DEFAULT '{}'::jsonb,
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT "ModelRegistry_ModelName_ModelVersion_key" UNIQUE ("ModelName", "ModelVersion")
);

-- 2. Bảng lịch sử huấn luyện mô hình AI
CREATE TABLE IF NOT EXISTS ai."ModelTrainingRuns" (
    "Id" BIGSERIAL PRIMARY KEY,
    "ModelName" VARCHAR(128) NOT NULL,
    "ModelVersion" VARCHAR(64) NOT NULL,
    "Status" VARCHAR(32) NOT NULL,
    "TrainingStartedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "TrainingFinishedAt" TIMESTAMPTZ,
    "TrainingRows" BIGINT NOT NULL DEFAULT 0,
    "ValidationMetrics" JSONB NOT NULL DEFAULT '{}'::jsonb,
    "ErrorSummary" TEXT,
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 3. Bảng AI Dự báo doanh thu, tỷ lệ lấp đầy & nhu cầu thuê (AI #5)
CREATE TABLE IF NOT EXISTS ai."ForecastResults" (
    "Id" BIGSERIAL PRIMARY KEY,
    "ModelName" VARCHAR(128) NOT NULL,
    "ModelVersion" VARCHAR(64) NOT NULL,
    "TargetName" VARCHAR(32) NOT NULL,
    "PeriodStart" DATE NOT NULL,
    "PeriodEnd" DATE NOT NULL,
    "PredictedValue" NUMERIC(14,2) NOT NULL,
    "LowerBound" NUMERIC(14,2),
    "UpperBound" NUMERIC(14,2),
    "InputSummary" JSONB NOT NULL DEFAULT '{}'::jsonb,
    "RiskScore" NUMERIC(5,4) NOT NULL DEFAULT 0,
    "SeverityLevel" VARCHAR(32) NOT NULL DEFAULT 'LOW',
    "Reason" TEXT NOT NULL DEFAULT '',
    "SuggestedRent" NUMERIC(14,2),
    "GeneratedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT "ForecastResults_ModelName_ModelVersion_TargetName_PeriodSta_key" 
        UNIQUE ("ModelName", "ModelVersion", "TargetName", "PeriodStart"),
    CONSTRAINT "ForecastResults_TargetName_check" 
        CHECK ("TargetName"::text = ANY (ARRAY['REVENUE'::character varying, 'OCCUPANCY'::character varying, 'RENTAL_DEMAND'::character varying]::text[])),
    CONSTRAINT "ForecastResults_check" 
        CHECK ("PeriodEnd" >= "PeriodStart")
);

-- Bổ sung các cột nếu bảng đã tồn tại từ phiên bản cũ
ALTER TABLE ai."ForecastResults" 
    ADD COLUMN IF NOT EXISTS "RiskScore" NUMERIC(5,4) DEFAULT 0,
    ADD COLUMN IF NOT EXISTS "SeverityLevel" VARCHAR(32) DEFAULT 'LOW',
    ADD COLUMN IF NOT EXISTS "Reason" TEXT DEFAULT '',
    ADD COLUMN IF NOT EXISTS "SuggestedRent" NUMERIC(14,2);

-- 4. Bảng kiểm định thực tế sau khi qua tháng dự báo
CREATE TABLE IF NOT EXISTS ai."ForecastEvaluations" (
    "Id" BIGSERIAL PRIMARY KEY,
    "ForecastResultId" BIGINT NOT NULL,
    "ActualValue" NUMERIC(14,2) NOT NULL,
    "EvaluatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT "ForecastEvaluations_ForecastResultId_key" UNIQUE ("ForecastResultId")
);

-- 5. Bảng phát hiện bất thường nghiệp vụ (AI #4)
CREATE TABLE IF NOT EXISTS ai."BusinessAnomalies" (
    "Id" BIGSERIAL PRIMARY KEY,
    "SourceTable" VARCHAR(64) NOT NULL,
    "SourceId" VARCHAR(64) NOT NULL,
    "AnomalyType" VARCHAR(64) NOT NULL,
    "AnomalyScore" NUMERIC(5,4) NOT NULL,
    "Explanation" JSONB NOT NULL DEFAULT '{}'::jsonb,
    "ModelName" VARCHAR(128) NOT NULL,
    "ModelVersion" VARCHAR(64) NOT NULL,
    "ReviewStatus" VARCHAR(32) NOT NULL DEFAULT 'PENDING',
    "DetectedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "ReviewedBy" VARCHAR(128),
    "ReviewedAt" TIMESTAMPTZ
);

-- 6. Bảng ghi nhớ vị trí quét bản ghi nghiệp vụ
CREATE TABLE IF NOT EXISTS ai."BusinessAnomalyScanState" (
    "SourceTable" VARCHAR(64) PRIMARY KEY,
    "LastSourceId" BIGINT NOT NULL DEFAULT 0,
    "UpdatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 7. Bảng sự kiện bảo mật (AI #1)
CREATE TABLE IF NOT EXISTS ai."SecurityEvents" (
    "Id" BIGSERIAL PRIMARY KEY,
    "UserId" VARCHAR(128),
    "SessionId" VARCHAR(128),
    "RequestId" VARCHAR(128),
    "EventType" VARCHAR(64) NOT NULL,
    "Action" VARCHAR(128),
    "TargetObject" VARCHAR(128),
    "SourceIp" INET,
    "RoutePath" VARCHAR(256),
    "HttpMethod" VARCHAR(16),
    "StatusCode" INT,
    "OccurredAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "RowsReturned" BIGINT,
    "ResponseBytes" BIGINT,
    "DurationMs" DOUBLE PRECISION,
    "Success" BOOLEAN,
    "RequestCount1m" INT DEFAULT 0,
    "FailedLoginCount5m" INT DEFAULT 0,
    "DistinctRoutes10m" INT DEFAULT 0,
    "AccessDeniedCount5m" INT DEFAULT 0,
    "IsPrivilegedAction" BOOLEAN DEFAULT FALSE,
    "IsOffHours" BOOLEAN DEFAULT FALSE,
    "IsOutsideAllowedScope" BOOLEAN DEFAULT FALSE,
    "IsBaselineEligible" BOOLEAN DEFAULT TRUE,
    "GroundTruthLabel" VARCHAR(64),
    "ProcessingStatus" VARCHAR(32) DEFAULT 'PENDING',
    "ProcessingAttempts" INT DEFAULT 0,
    "LastProcessingError" TEXT,
    "ProcessedAt" TIMESTAMPTZ,
    "Metadata" JSONB DEFAULT '{}'::jsonb,
    "AIProcessedAt" TIMESTAMPTZ,
    "AIModelScore" NUMERIC(5,4),
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 8. Bảng cảnh báo an ninh bảo mật
CREATE TABLE IF NOT EXISTS ai."SecurityAlerts" (
    "Id" BIGSERIAL PRIMARY KEY,
    "EventId" BIGINT,
    "UserId" VARCHAR(128),
    "LoaiHanhVi" VARCHAR(64) NOT NULL,
    "RiskScore" NUMERIC(5,4) NOT NULL,
    "NguyenNhanGiaiThich" TEXT,
    "YeuCauKichHoatRLS" BOOLEAN DEFAULT FALSE,
    "TrangThaiXuLy" VARCHAR(32) DEFAULT 'NEW',
    "MucDoCanhBao" VARCHAR(32) DEFAULT 'MEDIUM',
    "AnomalyScore" DOUBLE PRECISION,
    "KhuyenNghi" TEXT,
    "ModelVersion" VARCHAR(64),
    "Evidence" JSONB DEFAULT '{}'::jsonb,
    "ThoiGianPhatHien" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "ReviewedBy" VARCHAR(128),
    "ReviewedAt" TIMESTAMPTZ
);

-- 9. Bảng phản hồi nhãn cảnh báo từ quản trị viên
CREATE TABLE IF NOT EXISTS ai."SecurityFeedback" (
    "Id" BIGSERIAL PRIMARY KEY,
    "AlertId" BIGINT,
    "ReviewerId" VARCHAR(128),
    "Label" VARCHAR(32),
    "Notes" TEXT,
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 10. Bảng thông báo AI gửi đến Admin
CREATE TABLE IF NOT EXISTS ai."AdminNotifications" (
    "Id" BIGSERIAL PRIMARY KEY,
    "NotificationType" VARCHAR(64) NOT NULL,
    "SourceTable" VARCHAR(64),
    "SourceId" VARCHAR(64),
    "Title" VARCHAR(256) NOT NULL,
    "Message" TEXT NOT NULL,
    "Severity" VARCHAR(32) NOT NULL DEFAULT 'INFO',
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "IsRead" BOOLEAN NOT NULL DEFAULT FALSE,
    "ReadAt" TIMESTAMPTZ,
    "Payload" JSONB DEFAULT '{}'::jsonb
);
