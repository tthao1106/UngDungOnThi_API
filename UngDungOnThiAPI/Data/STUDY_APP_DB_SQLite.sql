-- =====================================================
-- STUDY_APP_DB (SQLite)
-- Chuyển từ SQL Server sang SQLite
-- Tạo file DB: sqlite3 study_app.db < study_app_sqlite.sql
-- =====================================================

-- Bắt buộc bật để SQLite kiểm tra khóa ngoại (phải bật mỗi lần mở kết nối)
PRAGMA foreign_keys = ON;

-- Xóa bảng cũ (thứ tự ngược với thứ tự tạo) để chạy lại script nhiều lần
DROP TABLE IF EXISTS REPORT;
DROP TABLE IF EXISTS ADMIN_LOG;
DROP TABLE IF EXISTS STUDY_MATERIAL;
DROP TABLE IF EXISTS STUDY_SESSION;
DROP TABLE IF EXISTS USER_NOTIFICATION;
DROP TABLE IF EXISTS NOTIFICATION;
DROP TABLE IF EXISTS DEVICE;
DROP TABLE IF EXISTS STUDY_PLAN_DETAIL;
DROP TABLE IF EXISTS STUDY_PLAN;
DROP TABLE IF EXISTS STUDENT_ANSWER;
DROP TABLE IF EXISTS ATTEMPT;
DROP TABLE IF EXISTS EXAM_QUESTION;
DROP TABLE IF EXISTS EXAM;
DROP TABLE IF EXISTS ANSWER;
DROP TABLE IF EXISTS QUESTION;
DROP TABLE IF EXISTS ACCOUNT;
DROP TABLE IF EXISTS SCHOOL;
DROP TABLE IF EXISTS TOPIC;
DROP TABLE IF EXISTS "SUBJECT";
DROP TABLE IF EXISTS "ROLE";

-- Quy ước kiểu dữ liệu:
--   VARCHAR/NVARCHAR  -> TEXT
--   INT               -> INTEGER
--   FLOAT             -> REAL
--   BIT               -> INTEGER (0/1, có CHECK)
--   DATE/DATETIME     -> TEXT (định dạng ISO 'YYYY-MM-DD HH:MM:SS')


CREATE TABLE "ROLE"
(
    RoleID   TEXT NOT NULL,
    RoleName TEXT NOT NULL,

    PRIMARY KEY (RoleID),
    CONSTRAINT CK_Role_Name CHECK (RoleName IN ('STUDENT', 'TEACHER', 'HEAD_OF_SUBJECT', 'ADMIN'))
);


CREATE TABLE "SUBJECT"
(
    SubjectID   TEXT NOT NULL,
    SubjectName TEXT NOT NULL,
    Description TEXT,
    Status      INTEGER DEFAULT 1 CHECK (Status IN (0, 1)),

    PRIMARY KEY (SubjectID)
);


CREATE TABLE TOPIC
(
    TopicID     TEXT NOT NULL PRIMARY KEY,
    TopicName   TEXT NOT NULL,
    SubjectID   TEXT NOT NULL,
    Description TEXT NULL,
    Status      INTEGER NULL DEFAULT 1 CHECK (Status IN (0, 1)),

    CONSTRAINT FK_Topic_Subject FOREIGN KEY (SubjectID) REFERENCES "SUBJECT"(SubjectID)
);


CREATE TABLE SCHOOL
(
    SchoolID    TEXT PRIMARY KEY,
    SchoolName  TEXT NOT NULL,
    Address     TEXT NOT NULL,
    Email       TEXT NOT NULL,
    PhoneNumber TEXT,
    Status      INTEGER CHECK (Status IN (0, 1))
);


CREATE TABLE ACCOUNT
(
    AccountID       TEXT NOT NULL,
    Email           TEXT NOT NULL,
    Password        TEXT NULL,
    FullName        TEXT NOT NULL,
    Avatar          TEXT NULL,
    RoleID          TEXT NOT NULL,
    SchoolID        TEXT NULL,
    SubjectID       TEXT NULL,
    AppointmentDate TEXT NULL,
    Status          INTEGER NOT NULL DEFAULT 1 CHECK (Status IN (0, 1)),
    CreatedDate     TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT PK_Account PRIMARY KEY (AccountID),
    CONSTRAINT UQ_Account_Email UNIQUE (Email),
    CONSTRAINT FK_Acc_School FOREIGN KEY (SchoolID) REFERENCES SCHOOL(SchoolID),
    CONSTRAINT FK_Acc_Subject FOREIGN KEY (SubjectID) REFERENCES "SUBJECT"(SubjectID),
    CONSTRAINT FK_Account_Role FOREIGN KEY (RoleID) REFERENCES "ROLE"(RoleID)
);


CREATE TABLE QUESTION
(
    QuestionID      TEXT NOT NULL PRIMARY KEY,
    QuestionContent TEXT NOT NULL,
    QuestionType    TEXT NULL,
    Difficulty      TEXT NULL,
    ScopeType       TEXT NOT NULL DEFAULT 'SYSTEM',
    SchoolID        TEXT NULL,
    Explanation     TEXT NULL,
    TopicID         TEXT NULL,
    ImageSource     TEXT NULL,
    AccountID       TEXT NOT NULL,
    ImageAnswer     TEXT NULL,

    CONSTRAINT CK_QUESTION_SCOPE CHECK
    (
        (ScopeType = 'SYSTEM' AND SchoolID IS NULL)
        OR
        (ScopeType = 'SCHOOL' AND SchoolID IS NOT NULL)
    ),
    CONSTRAINT FK_Question_Topic FOREIGN KEY (TopicID) REFERENCES TOPIC(TopicID),
    CONSTRAINT FK_Question_School FOREIGN KEY (SchoolID) REFERENCES SCHOOL(SchoolID),
    CONSTRAINT FK_Question_Account FOREIGN KEY (AccountID) REFERENCES ACCOUNT(AccountID)
);


CREATE TABLE ANSWER
(
    AnswerID      TEXT NOT NULL,
    AnswerContent TEXT NOT NULL,
    AnswerLetter  TEXT NOT NULL CHECK (length(AnswerLetter) = 1),
    IsCorrect     INTEGER CHECK (IsCorrect IN (0, 1)),
    QuestionID    TEXT NOT NULL,

    CONSTRAINT PK_Answer PRIMARY KEY (AnswerID, QuestionID),
    CONSTRAINT FK_Answer_Question FOREIGN KEY (QuestionID) REFERENCES QUESTION(QuestionID)
);


CREATE TABLE EXAM
(
    ExamID         TEXT NOT NULL PRIMARY KEY,
    ExamName       TEXT NOT NULL,
    Description    TEXT NULL,
    Duration       INTEGER,
    TotalQuestions INTEGER,
    ScopeType      TEXT NOT NULL DEFAULT 'SYSTEM',
    SchoolID       TEXT NULL,
    AccountID      TEXT,
    SubjectID      TEXT,
    ExamType       TEXT,
    CreatedDate    TEXT,
    Status         INTEGER DEFAULT 1 CHECK (Status IN (0, 1)),

    CONSTRAINT CK_EXAM_SCOPE CHECK
    (
        (ScopeType = 'SYSTEM' AND SchoolID IS NULL)
        OR
        (ScopeType = 'SCHOOL' AND SchoolID IS NOT NULL)
    ),
    CONSTRAINT FK_Exam_School FOREIGN KEY (SchoolID) REFERENCES SCHOOL(SchoolID),
    CONSTRAINT FK_Exam_Teacher FOREIGN KEY (AccountID) REFERENCES ACCOUNT(AccountID)
);


CREATE TABLE EXAM_QUESTION
(
    ExamID        TEXT NOT NULL,
    QuestionID    TEXT NOT NULL,
    QuestionOrder INTEGER NOT NULL, -- thứ tự trong đề
    PartNumber    INTEGER NULL,

    CONSTRAINT PK_ExamQuestion PRIMARY KEY (ExamID, QuestionID),
    CONSTRAINT FK_ExamQuestion_Exam FOREIGN KEY (ExamID) REFERENCES EXAM(ExamID),
    CONSTRAINT FK_ExamQuestion_Question FOREIGN KEY (QuestionID) REFERENCES QUESTION(QuestionID),
    CONSTRAINT UQ_Exam_QuestionOrder UNIQUE (ExamID, QuestionOrder)
);


CREATE TABLE ATTEMPT
(
    AttemptID     TEXT NOT NULL PRIMARY KEY,
    AccountID     TEXT NOT NULL,
    ExamID        TEXT NOT NULL,
    StartTime     TEXT,
    EndTime       TEXT,
    Score         REAL,
    AttemptStatus TEXT,

    CONSTRAINT FK_Attempt_Account FOREIGN KEY (AccountID) REFERENCES ACCOUNT(AccountID),
    CONSTRAINT FK_Attempt_Exam FOREIGN KEY (ExamID) REFERENCES EXAM(ExamID)
);


CREATE TABLE STUDENT_ANSWER
(
    StudentAnswerID TEXT NOT NULL PRIMARY KEY,
    AttemptID       TEXT NOT NULL,
    QuestionID      TEXT NOT NULL,
    AnswerID        TEXT NULL,
    AnswerText      TEXT NULL,
    TrueFalseAnswers TEXT NULL,
    IsCorrect       INTEGER DEFAULT 0 CHECK (IsCorrect IN (0, 1)),
    IsMarked        INTEGER DEFAULT 0 CHECK (IsMarked IN (0, 1)),
    AnsweredAt      TEXT,

    CONSTRAINT FK_StudentAnswer_Attempt FOREIGN KEY (AttemptID) REFERENCES ATTEMPT(AttemptID),
    CONSTRAINT FK_StudentAnswer_Question FOREIGN KEY (QuestionID) REFERENCES QUESTION(QuestionID),
    CONSTRAINT FK_StudentAnswer_Answer FOREIGN KEY (AnswerID, QuestionID) REFERENCES ANSWER(AnswerID, QuestionID),
    CONSTRAINT UQ_Student_Attempt_Question UNIQUE (AttemptID, QuestionID)
);


CREATE TABLE STUDY_PLAN
(
    StudyPlanID    TEXT NOT NULL PRIMARY KEY,
    AccountID      TEXT NOT NULL,
    PlanName       TEXT NULL,
    StartDate      TEXT,
    TargetExamDate TEXT,
    Goal           TEXT,
    PlanStatus     TEXT,

    CONSTRAINT FK_StudyPlan_Account FOREIGN KEY (AccountID) REFERENCES ACCOUNT(AccountID)
);


CREATE TABLE STUDY_PLAN_DETAIL
(
    StudyPlanDetailID TEXT NOT NULL PRIMARY KEY,
    StudyPlanID       TEXT NOT NULL,
    SubjectID         TEXT NOT NULL,
    TopicID           TEXT NULL,
    StudyDate         TEXT,
    Content           TEXT,
    Status            TEXT,
    Note              TEXT,

    CONSTRAINT FK_StudyPlanDetail_StudyPlan FOREIGN KEY (StudyPlanID) REFERENCES STUDY_PLAN(StudyPlanID),
    CONSTRAINT FK_StudyPlanDetail_Subject FOREIGN KEY (SubjectID) REFERENCES "SUBJECT"(SubjectID),
    CONSTRAINT FK_StudyPlanDetail_Topic FOREIGN KEY (TopicID) REFERENCES TOPIC(TopicID)
);


CREATE TABLE DEVICE
(
    DeviceID        TEXT NOT NULL,
    AccountID       TEXT NOT NULL,
    FCMToken        TEXT NULL,
    DeviceName      TEXT NULL,
    OperatingSystem TEXT NULL,
    LastActive      TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT PK_Device PRIMARY KEY (DeviceID),
    CONSTRAINT FK_Device_Account FOREIGN KEY (AccountID) REFERENCES ACCOUNT(AccountID) ON DELETE CASCADE
);


CREATE TABLE NOTIFICATION
(
    NotificationID   TEXT NOT NULL,
    Title            TEXT NOT NULL,
    Content          TEXT NOT NULL,
    NotificationType TEXT NOT NULL DEFAULT 'OTHER',
    CreatedDate      TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
    SentDate         TEXT NULL,
    CreatedBy        TEXT NOT NULL,

    CONSTRAINT PK_Notification PRIMARY KEY (NotificationID),
    CONSTRAINT FK_Notification_Account FOREIGN KEY (CreatedBy) REFERENCES ACCOUNT(AccountID),
    CONSTRAINT CK_Notification_Type CHECK
    (
        NotificationType IN ('EXAM_SCHEDULE', 'UPDATE', 'CORRECTION', 'LEARNING', 'OTHER')
    )
);


CREATE TABLE USER_NOTIFICATION
(
    NotificationID TEXT NOT NULL,
    AccountID      TEXT NOT NULL,
    IsRead         INTEGER NOT NULL DEFAULT 0 CHECK (IsRead IN (0, 1)),
    ReceivedDate   TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ReadDate       TEXT NULL,

    CONSTRAINT PK_UserNotification PRIMARY KEY (NotificationID, AccountID),
    CONSTRAINT FK_UserNotification_Notification FOREIGN KEY (NotificationID) REFERENCES NOTIFICATION(NotificationID) ON DELETE CASCADE,
    CONSTRAINT FK_UserNotification_Account FOREIGN KEY (AccountID) REFERENCES ACCOUNT(AccountID)
);


CREATE TABLE STUDY_SESSION
(
    StudySessionID TEXT PRIMARY KEY,
    AccountID      TEXT NOT NULL,

    -- Thông tin phiên học
    StartTime      TEXT NOT NULL,
    EndTime        TEXT NULL,
    TotalDuration  INTEGER NOT NULL DEFAULT 0,
    Status         TEXT,

    -- Thông tin Pomodoro
    StudyDuration  INTEGER NOT NULL DEFAULT 25,
    BreakDuration  INTEGER NOT NULL DEFAULT 5,
    TotalCycles    INTEGER NOT NULL DEFAULT 0,
    CurrentCycle   INTEGER NOT NULL DEFAULT 0,

    CONSTRAINT FK_StudySession_Account FOREIGN KEY (AccountID) REFERENCES ACCOUNT(AccountID)
);


CREATE TABLE STUDY_MATERIAL
(
    MaterialID   TEXT PRIMARY KEY,
    AccountID    TEXT,
    MaterialName TEXT,
    Description  TEXT,
    FilePath     TEXT,
    UpdatedDate  TEXT,
    SchoolID     TEXT NULL,
    ScopeType    TEXT NOT NULL DEFAULT 'SYSTEM',

    CONSTRAINT CK_MATERIAL_SCOPE CHECK
    (
        (ScopeType = 'SYSTEM' AND SchoolID IS NULL)
        OR
        (ScopeType = 'SCHOOL' AND SchoolID IS NOT NULL)
    ),
    CONSTRAINT FK_StudyMaterial_School FOREIGN KEY (SchoolID) REFERENCES SCHOOL(SchoolID),
    CONSTRAINT FK_StudyMaterial_Account FOREIGN KEY (AccountID) REFERENCES ACCOUNT(AccountID)
);


CREATE TABLE ADMIN_LOG
(
    LogID         TEXT PRIMARY KEY,
    AccountID     TEXT,
    Action        TEXT,
    AffectedTable TEXT,
    ActionTime    TEXT,

    CONSTRAINT FK_AdminLog_Admin FOREIGN KEY (AccountID) REFERENCES ACCOUNT(AccountID)
);


CREATE TABLE REPORT
(
    ReportID    TEXT PRIMARY KEY,
    AccountID   TEXT,
    ReportType  TEXT,
    Content     TEXT,
    CreatedDate TEXT,

    CONSTRAINT FK_Report_Account FOREIGN KEY (AccountID) REFERENCES ACCOUNT(AccountID)
);


-- =====================================================
-- Index cho các truy vấn hay dùng (tùy chọn)
-- =====================================================
CREATE INDEX IX_Question_Topic      ON QUESTION(TopicID);
CREATE INDEX IX_Answer_Question     ON ANSWER(QuestionID);
CREATE INDEX IX_Attempt_Account     ON ATTEMPT(AccountID);
CREATE INDEX IX_StudentAnswer_Att   ON STUDENT_ANSWER(AttemptID);
CREATE INDEX IX_UserNoti_Account    ON USER_NOTIFICATION(AccountID, IsRead);


-- =====================================================
-- Dữ liệu nền tối thiểu (Role cố định)
-- =====================================================
INSERT INTO "ROLE" (RoleID, RoleName) VALUES
    ('R01', 'STUDENT'),
    ('R02', 'TEACHER'),
    ('R03', 'HEAD_OF_SUBJECT'),
    ('R04', 'ADMIN');