using Microsoft.Extensions.FileProviders;
using Microsoft.EntityFrameworkCore;
using UngDungOnThiAPI.DataAccess;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Microsoft.OpenApi.Models;
using UngDungOnThiAPI.Services;
using UngDungOnThiAPI.Models.Entities;
using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;


var builder = WebApplication.CreateBuilder(args);
var firebaseProjectId = builder.Configuration["Firebase:ProjectId"]
    ?? throw new InvalidOperationException("Missing Firebase:ProjectId");

var firebaseCredentialPath = builder.Configuration["Firebase:CredentialPath"]
    ?? throw new InvalidOperationException("Missing Firebase:CredentialPath");

var credentialFullPath = Path.GetFullPath(
    firebaseCredentialPath,
    builder.Environment.ContentRootPath
);

if (!File.Exists(credentialFullPath))
{
    throw new FileNotFoundException(
        "Không tìm thấy Firebase Service Account JSON.",
        credentialFullPath
    );
}

FirebaseApp.Create(new AppOptions
{
    Credential = GoogleCredential.FromFile(credentialFullPath),
    ProjectId = firebaseProjectId
});
if (!string.IsNullOrEmpty(builder.Environment.WebRootPath))
{
    Directory.CreateDirectory(builder.Environment.WebRootPath);
}

// Đường dẫn đến SQLite database
string dbPath = Path.Combine(
    builder.Environment.ContentRootPath,
    "Data",
    "study_app.db"
);

// Đăng ký kết nối SQLite
builder.Services.AddDbContext<StudyAppContext>(options =>
    options.UseSqlite($"Data Source={dbPath}")
);
builder.Services.AddScoped<NotificationPushService>();
builder.Services.AddHostedService<NotificationScheduler>();

// Đăng ký Controllers và Swagger
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Nhập JWT Token"
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

var jwtKey = builder.Configuration["Jwt:Key"]?? throw new InvalidOperationException("Missing JWT Key");
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ClockSkew = TimeSpan.FromSeconds(15),

    };
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFlutterWeb", policy =>
    {
        policy
            .AllowAnyOrigin()
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});


// Cho phép Flutter (kể cả Flutter web) gọi API
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
    });
});

var app = builder.Build();
await EnsureNotificationScheduleColumnsAsync(app.Services);
await EnsureStudentAnswerColumnsAsync(app.Services);
await EnsureQuestionTypeColumnAsync(app.Services);
await EnsureExamQuestionPartColumnAsync(app.Services);
await EnsureApprovalColumnsAsync(app.Services);
await EnsureSchoolStaffAccountsAsync(app.Services);
await EnsureAssignmentTablesAsync(app.Services);
await EnsureQuestionSampleDataAsync(app.Services);
await EnsureThptqg2025SampleExamsAsync(app.Services);

// Cấu hình Swagger
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseCors("AllowAll");

// Phục vụ ảnh của đề thi
var datasetDir = Path.Combine(builder.Environment.ContentRootPath, "Dataset", "Subject");
if (Directory.Exists(datasetDir))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(datasetDir),
        RequestPath = "/dataset"
    });
}

app.UseCors("Flutter");
app.UseCors("AllowFlutterWeb");

app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();


app.MapControllers();

Console.WriteLine(BCrypt.Net.BCrypt.HashPassword("123456"));
app.Run();

static async Task EnsureNotificationScheduleColumnsAsync(IServiceProvider services)
{
    using var scope = services.CreateScope();
    var context = scope.ServiceProvider.GetRequiredService<StudyAppContext>();
    await context.Database.OpenConnectionAsync();
    try
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var connection = context.Database.GetDbConnection();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "PRAGMA table_info('NOTIFICATION');";
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                columns.Add(reader.GetString(1));
            }
        }

        var newColumnStatements = new Dictionary<string, string>
        {
            ["IsSent"] = "ALTER TABLE NOTIFICATION ADD COLUMN IsSent INTEGER NOT NULL DEFAULT 1;",
            ["RecipientCount"] = "ALTER TABLE NOTIFICATION ADD COLUMN RecipientCount INTEGER NOT NULL DEFAULT 0;",
            ["AudienceRoleNames"] = "ALTER TABLE NOTIFICATION ADD COLUMN AudienceRoleNames TEXT NULL;",
            ["SchoolID"] = "ALTER TABLE NOTIFICATION ADD COLUMN SchoolID TEXT NULL;"
        };
        foreach (var (name, statement) in newColumnStatements)
        {
            if (!columns.Contains(name))
            {
                await context.Database.ExecuteSqlRawAsync(statement);
            }
        }
    }
    finally
    {
        await context.Database.CloseConnectionAsync();
    }
}

static async Task EnsureStudentAnswerColumnsAsync(IServiceProvider services)
{
    using var scope = services.CreateScope();
    var context = scope.ServiceProvider.GetRequiredService<StudyAppContext>();
    await context.Database.OpenConnectionAsync();
    try
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var connection = context.Database.GetDbConnection();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "PRAGMA table_info('STUDENT_ANSWER');";
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                columns.Add(reader.GetString(1));
            }
        }

        if (!columns.Contains("StudentAnswerID"))
        {
            throw new InvalidOperationException(
                "Không tìm thấy bảng STUDENT_ANSWER trong SQLite database.");
        }

        var newColumnStatements = new Dictionary<string, string>
        {
            ["AnswerText"] =
                "ALTER TABLE STUDENT_ANSWER ADD COLUMN AnswerText TEXT NULL;",
            ["TrueFalseAnswers"] =
                "ALTER TABLE STUDENT_ANSWER ADD COLUMN TrueFalseAnswers TEXT NULL;"
        };
        foreach (var (name, statement) in newColumnStatements)
        {
            if (!columns.Contains(name))
            {
                await context.Database.ExecuteSqlRawAsync(statement);
            }
        }
    }
    finally
    {
        await context.Database.CloseConnectionAsync();
    }
}

static async Task EnsureQuestionTypeColumnAsync(IServiceProvider services)
{
    using var scope = services.CreateScope();
    var context = scope.ServiceProvider.GetRequiredService<StudyAppContext>();
    await context.Database.OpenConnectionAsync();
    try
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var connection = context.Database.GetDbConnection();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "PRAGMA table_info('QUESTION');";
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                columns.Add(reader.GetString(1));
            }
        }

        if (!columns.Contains("QuestionType"))
        {
            await context.Database.ExecuteSqlRawAsync(
                "ALTER TABLE QUESTION ADD COLUMN QuestionType TEXT NULL;");
        }

        await context.Database.ExecuteSqlRawAsync(
            """
            UPDATE QUESTION
            SET QuestionType = CASE
                WHEN QuestionContent LIKE 'Đọc hiểu%' THEN 'LITERATURE_READING'
                WHEN QuestionContent LIKE 'Viết%' THEN 'LITERATURE_WRITING'
                WHEN EXISTS (
                    SELECT 1
                    FROM EXAM_QUESTION
                    JOIN EXAM ON EXAM.ExamID = EXAM_QUESTION.ExamID
                    WHERE EXAM_QUESTION.QuestionID = QUESTION.QuestionID
                      AND EXAM.ExamType = 'DATASET'
                ) THEN 'MULTIPLE_CHOICE'
                ELSE (
                    SELECT CASE
                        WHEN COUNT(*) = 1 THEN 'SHORT_ANSWER'
                        WHEN COUNT(*) = 4
                            AND SUM(CASE WHEN IsCorrect = 1 THEN 1 ELSE 0 END) <> 1
                            THEN 'TRUE_FALSE'
                        WHEN COUNT(*) IN (2, 3)
                            AND SUM(CASE WHEN IsCorrect = 1 THEN 1 ELSE 0 END) = 1
                            THEN 'MULTIPLE_CHOICE'
                        ELSE NULL
                    END
                    FROM ANSWER
                    WHERE ANSWER.QuestionID = QUESTION.QuestionID
                )
            END
            WHERE QuestionType IS NULL;
            """);

        await context.Database.ExecuteSqlRawAsync(
            """
            UPDATE QUESTION
            SET TopicID = (
                SELECT TOPIC.TopicID
                FROM EXAM_QUESTION
                JOIN EXAM ON EXAM.ExamID = EXAM_QUESTION.ExamID
                JOIN TOPIC ON TOPIC.SubjectID = EXAM.SubjectID
                WHERE EXAM_QUESTION.QuestionID = QUESTION.QuestionID
                ORDER BY
                    CASE WHEN TOPIC.TopicName = 'Tổng hợp đề thi' THEN 0 ELSE 1 END,
                    TOPIC.TopicID
                LIMIT 1
            )
            WHERE TopicID IS NULL
              AND EXISTS (
                SELECT 1
                FROM EXAM_QUESTION
                JOIN EXAM ON EXAM.ExamID = EXAM_QUESTION.ExamID
                JOIN TOPIC ON TOPIC.SubjectID = EXAM.SubjectID
                WHERE EXAM_QUESTION.QuestionID = QUESTION.QuestionID
              );
            """);
    }
    finally
    {
        await context.Database.CloseConnectionAsync();
    }
}

static async Task EnsureExamQuestionPartColumnAsync(IServiceProvider services)
{
    using var scope = services.CreateScope();
    var context = scope.ServiceProvider.GetRequiredService<StudyAppContext>();
    await context.Database.OpenConnectionAsync();
    try
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var connection = context.Database.GetDbConnection();
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA table_info('EXAM_QUESTION');";
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            columns.Add(reader.GetString(1));
        }

        if (!columns.Contains("PartNumber"))
        {
            await context.Database.ExecuteSqlRawAsync(
                "ALTER TABLE EXAM_QUESTION ADD COLUMN PartNumber INTEGER NULL;");
        }
    }
    finally
    {
        await context.Database.CloseConnectionAsync();
    }
}

// Thêm cột trạng thái duyệt cho QUESTION và EXAM (chạy 1 lần, các dòng cũ mặc định là APPROVED)
static async Task EnsureApprovalColumnsAsync(IServiceProvider services)
{
    using var scope = services.CreateScope();
    var context = scope.ServiceProvider.GetRequiredService<StudyAppContext>();
    await context.Database.OpenConnectionAsync();
    try
    {
        var wanted = new (string Table, string Column, string Ddl)[]
        {
            ("QUESTION", "ApprovalStatus", "ALTER TABLE QUESTION ADD COLUMN ApprovalStatus TEXT NOT NULL DEFAULT 'APPROVED';"),
            ("QUESTION", "RejectReason",   "ALTER TABLE QUESTION ADD COLUMN RejectReason TEXT NULL;"),
            ("QUESTION", "CreatedDate",    "ALTER TABLE QUESTION ADD COLUMN CreatedDate TEXT NULL;"),
            ("EXAM",     "ApprovalStatus", "ALTER TABLE EXAM ADD COLUMN ApprovalStatus TEXT NOT NULL DEFAULT 'APPROVED';"),
            ("EXAM",     "RejectReason",   "ALTER TABLE EXAM ADD COLUMN RejectReason TEXT NULL;"),
        };

        foreach (var table in wanted.Select(w => w.Table).Distinct())
        {
            var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var connection = context.Database.GetDbConnection();
            await using (var command = connection.CreateCommand())
            {
                command.CommandText = $"PRAGMA table_info('{table}');";
                await using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    columns.Add(reader.GetString(1));
                }
            }

            foreach (var item in wanted.Where(w => w.Table == table && !columns.Contains(w.Column)))
            {
                await context.Database.ExecuteSqlRawAsync(item.Ddl);
            }
        }
    }
    finally
    {
        await context.Database.CloseConnectionAsync();
    }
}

// Tạo bảng ASSIGNMENT (giao bài) + ASSIGNMENT_SUBMISSION (bài nộp/chấm điểm) nếu chưa có,
// rồi thêm dữ liệu mẫu "đã giao trước" khi bảng còn trống.
static async Task EnsureAssignmentTablesAsync(IServiceProvider services)
{
    using var scope = services.CreateScope();
    var context = scope.ServiceProvider.GetRequiredService<StudyAppContext>();

    await context.Database.ExecuteSqlRawAsync(@"
        CREATE TABLE IF NOT EXISTS ASSIGNMENT (
            AssignmentId TEXT NOT NULL PRIMARY KEY,
            Title TEXT NOT NULL,
            ExamId TEXT NOT NULL REFERENCES EXAM(ExamID),
            ClassName TEXT NOT NULL,
            TeacherId TEXT NOT NULL REFERENCES ACCOUNT(AccountID),
            SchoolId TEXT NOT NULL,
            SubjectId TEXT NOT NULL,
            StartTime TEXT NOT NULL,
            DueTime TEXT NOT NULL,
            Note TEXT NULL,
            CreatedDate TEXT NOT NULL,
            Status TEXT NOT NULL DEFAULT 'ACTIVE'
        );");
    await context.Database.ExecuteSqlRawAsync(@"
        CREATE TABLE IF NOT EXISTS ASSIGNMENT_SUBMISSION (
            SubmissionId TEXT NOT NULL PRIMARY KEY,
            AssignmentId TEXT NOT NULL REFERENCES ASSIGNMENT(AssignmentId),
            StudentId TEXT NOT NULL REFERENCES ACCOUNT(AccountID),
            Content TEXT NOT NULL,
            SubmittedDate TEXT NOT NULL,
            Score REAL NULL,
            Comment TEXT NULL,
            Status TEXT NOT NULL DEFAULT 'SUBMITTED',
            GradedDate TEXT NULL,
            UNIQUE (AssignmentId, StudentId)
        );");

    if (await context.Assignments.AnyAsync()) return;

    var now = DateTime.UtcNow;
    var students = await context.Accounts
        .Where(a => a.RoleId == "R01" && a.SchoolId == "SC01" && a.Status == 1)
        .OrderBy(a => a.AccountId).Select(a => a.AccountId).ToListAsync();

    // (giáo viên, tên đề, lớp, bắt đầu, hạn nộp)
    var seeds = new (string Teacher, string Exam, string Class, DateTime Start, DateTime Due)[]
    {
        ("AC002", "Math_1",          "12A1", now.AddDays(-12), now.AddDays(-5)),
        ("AC002", "Math_2",          "12A2", now.AddDays(-1),  now.AddDays(6)),
        ("AC002", "Math_3",          "12A3", now.AddDays(3),   now.AddDays(10)),
        ("AC201", "Eng_1",           "12A1", now.AddDays(-9),  now.AddDays(-2)),
        ("AC201", "Eng_2",           "12A2", now.AddDays(-1),  now.AddDays(5)),
        ("AC202", "MET_Lit_OE_2020", "12A1", now.AddDays(-10), now.AddDays(-3)),
        ("AC202", "MET_Lit_IE_2023", "12A2", now.AddDays(-1),  now.AddDays(6)),
    };

    var created = new List<Assignment>();
    foreach (var s in seeds)
    {
        var teacher = await context.Accounts.FirstOrDefaultAsync(a => a.AccountId == s.Teacher);
        var exam = await context.Exams.FirstOrDefaultAsync(e => e.ExamName == s.Exam && !e.IsDeleted);
        if (teacher == null || exam == null || teacher.SchoolId == null || teacher.SubjectId == null) continue;
        var a = new Assignment
        {
            AssignmentId = "ASG" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant(),
            Title = exam.ExamName,
            ExamId = exam.ExamId,
            ClassName = s.Class,
            TeacherId = teacher.AccountId,
            SchoolId = teacher.SchoolId,
            SubjectId = teacher.SubjectId,
            StartTime = s.Start,
            DueTime = s.Due,
            Note = "Làm bài nghiêm túc, không dùng tài liệu.",
            CreatedDate = s.Start.AddDays(-1),
            Status = "ACTIVE"
        };
        created.Add(a);
        context.Assignments.Add(a);
    }

    // Bài nộp mẫu cho 2 bài giao môn Ngữ văn
    var essays = new[]
    {
        "Trong cuộc sống hiện đại, lòng biết ơn là một giá trị giúp con người gần nhau hơn. Biết ơn không chỉ là lời cảm ơn mà còn là hành động ghi nhớ và đền đáp những điều tốt đẹp mình nhận được từ gia đình, thầy cô và xã hội.\n\nTrước hết, lòng biết ơn tạo nên sự gắn kết giữa người với người. Khi ta biết trân trọng công lao của người khác, các mối quan hệ trở nên bền chặt và ấm áp hơn.",
        "Tuổi trẻ là quãng đời đẹp nhất, nhưng cũng là lúc ta phải đưa ra nhiều lựa chọn quan trọng. Theo tôi, điều cần thiết nhất là dám thử, dám sai và dám đứng dậy sau mỗi thất bại.\n\nNgười trẻ có sức khoẻ, có thời gian và có nhiều cơ hội để học hỏi. Nếu chỉ chờ đến khi chắc chắn mới hành động, ta sẽ bỏ lỡ rất nhiều điều.",
        "Đọc truyện ngắn, em ấn tượng với hình ảnh người mẹ tảo tần nhưng luôn dành tình thương cho con. Chi tiết người mẹ nhường phần cơm cho con khiến em xúc động. Qua đó, nhà văn muốn nhắn nhủ mỗi chúng ta hãy biết yêu thương cha mẹ khi còn có thể.",
    };
    var litAssignments = created.Where(a => a.SubjectId == "SUB_LIT").OrderBy(a => a.StartTime).ToList();
    for (var i = 0; i < Math.Min(students.Count, essays.Length) && litAssignments.Count > 0; i++)
    {
        var target = i < 2 ? litAssignments[0] : litAssignments[^1];
        var returned = i == 0;
        var draft = i == 1;
        context.AssignmentSubmissions.Add(new AssignmentSubmission
        {
            SubmissionId = "SUB" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant(),
            AssignmentId = target.AssignmentId,
            StudentId = students[i],
            Content = essays[i].Replace("\\n", "\n"),
            SubmittedDate = target.StartTime.AddHours(20 + i),
            Score = returned ? 8.0 : draft ? 7.5 : null,
            Comment = returned ? "Bố cục rõ ràng, lập luận chặt chẽ." : draft ? "Cần thêm dẫn chứng thực tế." : null,
            Status = returned ? "RETURNED" : draft ? "DRAFT" : "SUBMITTED",
            GradedDate = returned ? target.StartTime.AddDays(6) : null
        });
    }

    await context.SaveChangesAsync();
}

// Tài khoản Giáo viên / Trưởng bộ môn mẫu của trường SC01 để demo (mật khẩu 123456)
static async Task EnsureSchoolStaffAccountsAsync(IServiceProvider services)
{
    using var scope = services.CreateScope();
    var context = scope.ServiceProvider.GetRequiredService<StudyAppContext>();

    if (!await context.Schools.AnyAsync(s => s.SchoolId == "SC01")) return;

    var staff = new (string Id, string Email, string Name, string Role, string Subject)[]
    {
        ("AC201", "gv.anh.sc01@studyapp.vn",   "Phạm Thu Hà",       "R02", "SUB_ENG"),
        ("AC202", "gv.van.sc01@studyapp.vn",   "Đỗ Minh Châu",      "R02", "SUB_LIT"),
        ("AC203", "tbm.toan.sc01@studyapp.vn", "Nguyễn Văn Hùng",   "R03", "SUB_MATH"),
        ("AC204", "tbm.anh.sc01@studyapp.vn",  "Lê Thị Mai",        "R03", "SUB_ENG"),
        ("AC205", "tbm.van.sc01@studyapp.vn",  "Trần Quốc Việt",    "R03", "SUB_LIT"),
    };

    var changed = false;
    foreach (var s in staff)
    {
        var exists = await context.Accounts.AnyAsync(a => a.AccountId == s.Id || a.Email == s.Email);
        if (exists) continue;
        if (!await context.Subjects.AnyAsync(x => x.SubjectId == s.Subject)) continue;

        context.Accounts.Add(new Account
        {
            AccountId = s.Id,
            Email = s.Email,
            Password = BCrypt.Net.BCrypt.HashPassword("123456"),
            FullName = s.Name,
            RoleId = s.Role,
            SchoolId = "SC01",
            SubjectId = s.Subject,
            Status = 1,
            CreatedDate = DateTime.UtcNow
        });
        changed = true;
    }

    if (changed) await context.SaveChangesAsync();
}

static async Task EnsureQuestionSampleDataAsync(IServiceProvider services)
{
    using var scope = services.CreateScope();
    var context = scope.ServiceProvider.GetRequiredService<StudyAppContext>();
    var topicId = await context.Topics
        .Where(topic => topic.SubjectId == "SUB_MATH")
        .OrderBy(topic => topic.TopicName == "Tổng hợp đề thi" ? 0 : 1)
        .ThenBy(topic => topic.TopicId)
        .Select(topic => topic.TopicId)
        .FirstOrDefaultAsync();
    var literatureTopicId = await context.Topics
        .Where(topic => topic.SubjectId == "SUB_LIT")
        .OrderBy(topic => topic.TopicName == "Tổng hợp đề thi" ? 0 : 1)
        .ThenBy(topic => topic.TopicId)
        .Select(topic => topic.TopicId)
        .FirstOrDefaultAsync();
    if (topicId is null)
    {
        throw new InvalidOperationException(
            "Không thể thêm câu hỏi mẫu: chưa có chuyên đề Toán trong database.");
    }
    if (literatureTopicId is null)
    {
        throw new InvalidOperationException(
            "Không thể thêm câu hỏi mẫu: chưa có chuyên đề Ngữ văn trong database.");
    }
    if (!await context.Accounts.AnyAsync(account => account.AccountId == "AC001"))
    {
        throw new InvalidOperationException(
            "Không thể thêm câu hỏi mẫu: không tìm thấy tài khoản quản trị AC001.");
    }

    var sampleIds = new[]
    {
        "SAMPLE_TF_MATH_001",
        "SAMPLE_TF_MATH_002",
        "SAMPLE_TF_MATH_003",
        "SAMPLE_TF_MATH_004",
        "SAMPLE_SHORT_MATH_001",
        "SAMPLE_SHORT_MATH_002",
        "SAMPLE_SHORT_MATH_003",
        "SAMPLE_SHORT_MATH_004",
        "SAMPLE_SHORT_MATH_005",
        "SAMPLE_SHORT_MATH_006",
        "SAMPLE_LIT_READING_2025_001",
        "SAMPLE_LIT_WRITING_001",
        "SAMPLE_LIT_WRITING_002"
    };
    var existingIds = await context.Questions
        .Where(question => sampleIds.Contains(question.QuestionId))
        .Select(question => question.QuestionId)
        .ToHashSetAsync();

    var samples = new[]
    {
        new Question
        {
            QuestionId = "SAMPLE_TF_MATH_001",
            QuestionContent = "Cho hình chữ nhật ABCD có AB = 3 cm, BC = 4 cm. Xét các mệnh đề sau.",
            QuestionType = "TRUE_FALSE",
            Difficulty = "Thông hiểu",
            ScopeType = "SYSTEM",
            Explanation = "AC = 5 cm, diện tích là 12 cm², AB vuông góc BC; chu vi là 14 cm.",
            TopicId = topicId,
            AccountId = "AC001",
            Answers =
            [
                SampleAnswer("SAMPLE_TF_MATH_001_A", "Đường chéo AC dài 5 cm.", "A", true),
                SampleAnswer("SAMPLE_TF_MATH_001_B", "Diện tích hình chữ nhật là 12 cm².", "B", true),
                SampleAnswer("SAMPLE_TF_MATH_001_C", "Chu vi hình chữ nhật là 12 cm.", "C", false),
                SampleAnswer("SAMPLE_TF_MATH_001_D", "Hai cạnh AB và BC vuông góc.", "D", true)
            ]
        },
        new Question
        {
            QuestionId = "SAMPLE_TF_MATH_002",
            QuestionContent = "Xét phương trình x² + 1 = 0 trong tập số thực. Đánh giá từng mệnh đề.",
            QuestionType = "TRUE_FALSE",
            Difficulty = "Nhận biết",
            ScopeType = "SYSTEM",
            Explanation = "Phương trình không có nghiệm thực vì x² không âm với mọi x thực.",
            TopicId = topicId,
            AccountId = "AC001",
            Answers =
            [
                SampleAnswer("SAMPLE_TF_MATH_002_A", "Phương trình có nghiệm thực.", "A", false),
                SampleAnswer("SAMPLE_TF_MATH_002_B", "x = 1 là một nghiệm.", "B", false),
                SampleAnswer("SAMPLE_TF_MATH_002_C", "Biệt thức của phương trình bằng 0.", "C", false),
                SampleAnswer("SAMPLE_TF_MATH_002_D", "Phương trình có hai nghiệm thực phân biệt.", "D", false)
            ]
        },
        new Question
        {
            QuestionId = "SAMPLE_TF_MATH_003",
            QuestionContent = "Cho hàm số f(x) = (x - 2)² - 3. Xét các mệnh đề sau.",
            QuestionType = "TRUE_FALSE",
            Difficulty = "Vận dụng",
            ScopeType = "SYSTEM",
            Explanation = "Đồ thị có đỉnh (2, -3), hai nghiệm 2 ± √3 và hàm số đồng biến trên (2, +∞).",
            TopicId = topicId,
            AccountId = "AC001",
            Answers =
            [
                SampleAnswer("SAMPLE_TF_MATH_003_A", "Đỉnh đồ thị là (2, -3).", "A", true),
                SampleAnswer("SAMPLE_TF_MATH_003_B", "Giá trị nhỏ nhất của hàm số là 3.", "B", false),
                SampleAnswer("SAMPLE_TF_MATH_003_C", "Phương trình f(x) = 0 có hai nghiệm 2 ± √3.", "C", true),
                SampleAnswer("SAMPLE_TF_MATH_003_D", "Hàm số đồng biến trên khoảng (2, +∞).", "D", true)
            ]
        },
        new Question
        {
            QuestionId = "SAMPLE_TF_MATH_004",
            QuestionContent = "Cho hàm số f(x) = x² - 5x + 6. Xét các mệnh đề sau.",
            QuestionType = "TRUE_FALSE",
            Difficulty = "Vận dụng",
            ScopeType = "SYSTEM",
            Explanation = "f(x) = (x - 2)(x - 3); trục đối xứng là x = 2,5 và giá trị nhỏ nhất là -1/4.",
            TopicId = topicId,
            AccountId = "AC001",
            Answers =
            [
                SampleAnswer("SAMPLE_TF_MATH_004_A", "f(2) = 0.", "A", true),
                SampleAnswer("SAMPLE_TF_MATH_004_B", "f(3) = 0.", "B", true),
                SampleAnswer("SAMPLE_TF_MATH_004_C", "Trục đối xứng của đồ thị là x = 5.", "C", false),
                SampleAnswer("SAMPLE_TF_MATH_004_D", "Giá trị nhỏ nhất của hàm số là -1.", "D", false)
            ]
        },
        new Question
        {
            QuestionId = "SAMPLE_SHORT_MATH_001",
            QuestionContent = "Tính 2 mũ 11. Nhập kết quả gồm tối đa 4 ký tự.",
            QuestionType = "SHORT_ANSWER",
            Difficulty = "Nhận biết",
            ScopeType = "SYSTEM",
            Explanation = "2 mũ 11 bằng 2048.",
            TopicId = topicId,
            AccountId = "AC001",
            Answers = [SampleAnswer("SAMPLE_SHORT_MATH_001_A", "2048", "A", true)]
        },
        new Question
        {
            QuestionId = "SAMPLE_SHORT_MATH_002",
            QuestionContent = "Viết 1/4 dưới dạng số thập phân, tối đa 4 ký tự.",
            QuestionType = "SHORT_ANSWER",
            Difficulty = "Thông hiểu",
            ScopeType = "SYSTEM",
            Explanation = "1/4 = 0.25.",
            TopicId = topicId,
            AccountId = "AC001",
            Answers = [SampleAnswer("SAMPLE_SHORT_MATH_002_A", "0.25", "A", true)]
        },
        new Question
        {
            QuestionId = "SAMPLE_SHORT_MATH_003",
            QuestionContent = "Giải phương trình 3x = 21. Nhập giá trị x, tối đa 4 ký tự.",
            QuestionType = "SHORT_ANSWER",
            Difficulty = "Vận dụng",
            ScopeType = "SYSTEM",
            Explanation = "Chia hai vế cho 3, ta được x = 7.",
            TopicId = topicId,
            AccountId = "AC001",
            Answers = [SampleAnswer("SAMPLE_SHORT_MATH_003_A", "7", "A", true)]
        },
        new Question
        {
            QuestionId = "SAMPLE_SHORT_MATH_004",
            QuestionContent = "Tính giới hạn của sin(3x)/x khi x tiến tới 0. Nhập kết quả tối đa 4 ký tự.",
            QuestionType = "SHORT_ANSWER",
            Difficulty = "Vận dụng",
            ScopeType = "SYSTEM",
            Explanation = "Đặt u = 3x, giới hạn bằng 3.",
            TopicId = topicId,
            AccountId = "AC001",
            Answers = [SampleAnswer("SAMPLE_SHORT_MATH_004_A", "3", "A", true)]
        },
        new Question
        {
            QuestionId = "SAMPLE_SHORT_MATH_005",
            QuestionContent = "Tính tổng hai nghiệm của phương trình x² - 5x + 6 = 0. Nhập tối đa 4 ký tự.",
            QuestionType = "SHORT_ANSWER",
            Difficulty = "Thông hiểu",
            ScopeType = "SYSTEM",
            Explanation = "Theo Viète, tổng hai nghiệm bằng 5.",
            TopicId = topicId,
            AccountId = "AC001",
            Answers = [SampleAnswer("SAMPLE_SHORT_MATH_005_A", "5", "A", true)]
        },
        new Question
        {
            QuestionId = "SAMPLE_SHORT_MATH_006",
            QuestionContent = "Tính giá trị đạo hàm của y = x³ - 3x tại x = 2. Nhập tối đa 4 ký tự.",
            QuestionType = "SHORT_ANSWER",
            Difficulty = "Vận dụng",
            ScopeType = "SYSTEM",
            Explanation = "y' = 3x² - 3; tại x = 2, y' = 9.",
            TopicId = topicId,
            AccountId = "AC001",
            Answers = [SampleAnswer("SAMPLE_SHORT_MATH_006_A", "9", "A", true)]
        },
        new Question
        {
            QuestionId = "SAMPLE_LIT_READING_2025_001",
            QuestionContent = "Đọc hiểu\n\nNgữ liệu:\nTrong thư viện nhỏ của trường, Mai nhận thấy nhiều bạn chỉ tìm sách khi cần làm bài. Mai đề nghị mỗi tuần dành mười phút giới thiệu một cuốn sách mình yêu thích. Ban đầu, các bạn còn ngại. Sau vài tuần, góc đọc trở nên đông hơn; mỗi người không chỉ mượn sách mà còn kể lại điều mình rút ra. Mai hiểu rằng thói quen đọc có thể bắt đầu từ một lời mời giản dị và được nuôi dưỡng bằng sự sẻ chia.\n\nCác câu hỏi nhỏ:\n1. Mai đề nghị các bạn làm gì mỗi tuần? (Nhận biết, 1,0 điểm)\n2. Vì sao góc đọc trở nên đông hơn? (Thông hiểu, 1,0 điểm)\n3. Nêu một thông điệp có thể rút ra từ ngữ liệu. (Vận dụng, 1,0 điểm)\n4. Liên hệ một việc em có thể làm để duy trì thói quen đọc. (Vận dụng, 1,0 điểm)",
            QuestionType = "LITERATURE_READING",
            Difficulty = "Thông hiểu",
            ScopeType = "SYSTEM",
            Explanation = "Gợi ý: chia sẻ sách tạo hứng thú đọc; thói quen tốt có thể bắt đầu từ hành động nhỏ và sự tham gia của cộng đồng.",
            TopicId = literatureTopicId,
            AccountId = "AC001"
        },
        new Question
        {
            QuestionId = "SAMPLE_LIT_WRITING_001",
            QuestionContent = "Viết\n\nDạng bài: Nghị luận xã hội\n\nĐề bài:\nTrình bày suy nghĩ về vai trò của tinh thần tự học đối với học sinh.\n\nDung lượng: 200 chữ\n\nĐiểm tối đa: 2,0",
            QuestionType = "LITERATURE_WRITING",
            Difficulty = "Vận dụng",
            ScopeType = "SYSTEM",
            Explanation = "1. Nêu đúng vấn đề nghị luận — 0,25 điểm\n2. Giải thích và bàn luận vai trò của tinh thần tự học — 1,0 điểm\n3. Nêu dẫn chứng phù hợp — 0,5 điểm\n4. Diễn đạt rõ ràng, đúng chính tả — 0,25 điểm",
            TopicId = literatureTopicId,
            AccountId = "AC001"
        },
        new Question
        {
            QuestionId = "SAMPLE_LIT_WRITING_002",
            QuestionContent = "Viết\n\nDạng bài: Nghị luận xã hội\n\nĐề bài:\nTrình bày suy nghĩ về cách mỗi người có thể đóng góp tích cực cho cộng đồng nơi mình sống.\n\nDung lượng: 600 chữ\n\nĐiểm tối đa: 4,0",
            QuestionType = "LITERATURE_WRITING",
            Difficulty = "Vận dụng cao",
            ScopeType = "SYSTEM",
            Explanation = "Gợi ý chấm: xác định đúng vấn đề; lập luận mạch lạc; có dẫn chứng phù hợp; thể hiện quan điểm riêng; diễn đạt chuẩn mực.",
            TopicId = literatureTopicId,
            AccountId = "AC001"
        }
    };

    foreach (var sample in samples.Where(sample => !existingIds.Contains(sample.QuestionId)))
    {
        context.Questions.Add(sample);
    }

    if (samples.Any(sample => !existingIds.Contains(sample.QuestionId)))
    {
        await context.SaveChangesAsync();
    }

    var sampleDifficulties = samples.ToDictionary(
        sample => sample.QuestionId,
        sample => sample.Difficulty);
    var existingSamples = await context.Questions
        .Where(question => sampleIds.Contains(question.QuestionId))
        .ToListAsync();
    foreach (var question in existingSamples)
    {
        if (sampleDifficulties.TryGetValue(question.QuestionId, out var difficulty))
        {
            question.Difficulty = difficulty;
        }
    }

    await context.SaveChangesAsync();
}

static async Task EnsureThptqg2025SampleExamsAsync(IServiceProvider services)
{
    using var scope = services.CreateScope();
    var context = scope.ServiceProvider.GetRequiredService<StudyAppContext>();

    var mathMultipleChoiceIds = await context.Questions
        .Where(question =>
            question.Topic != null
            && question.Topic.SubjectId == "SUB_MATH"
            && question.QuestionType == "MULTIPLE_CHOICE")
        .OrderBy(question => question.QuestionId)
        .Select(question => question.QuestionId)
        .Take(12)
        .ToListAsync();
    var englishQuestionIds = await context.Questions
        .Where(question =>
            question.Topic != null
            && question.Topic.SubjectId == "SUB_ENG"
            && question.QuestionType == "MULTIPLE_CHOICE")
        .OrderBy(question => question.QuestionId)
        .Select(question => question.QuestionId)
        .Take(40)
        .ToListAsync();

    if (mathMultipleChoiceIds.Count != 12 || englishQuestionIds.Count != 40)
    {
        throw new InvalidOperationException(
            "Không đủ câu trắc nghiệm để tạo đề mẫu THPTQG 2025.");
    }

    var mathQuestions = new List<(string QuestionId, int PartNumber)>();
    mathQuestions.AddRange(
        mathMultipleChoiceIds.Select(questionId => (questionId, 1)));
    mathQuestions.AddRange(
        new[]
        {
            "SAMPLE_TF_MATH_001",
            "SAMPLE_TF_MATH_002",
            "SAMPLE_TF_MATH_003",
            "SAMPLE_TF_MATH_004"
        }.Select(questionId => (questionId, 2)));
    mathQuestions.AddRange(
        new[]
        {
            "SAMPLE_SHORT_MATH_001",
            "SAMPLE_SHORT_MATH_002",
            "SAMPLE_SHORT_MATH_003",
            "SAMPLE_SHORT_MATH_004",
            "SAMPLE_SHORT_MATH_005",
            "SAMPLE_SHORT_MATH_006"
        }.Select(questionId => (questionId, 3)));

    await AddSampleExamIfMissingAsync(
        context,
        "EXAM_THPTQG_2025_MATH_SAMPLE",
        "Đề mẫu cấu trúc THPTQG 2025 - Toán",
        "34 lệnh hỏi: 12 câu nhiều lựa chọn, 4 câu đúng/sai (mỗi câu 4 ý) và 6 câu trả lời ngắn. Đây là phân bố của đề luyện tập ứng dụng; cấu trúc Bộ GDĐT quy định tổng 34 lệnh hỏi và các dạng thức, không ấn định số lượng từng dạng. Nội dung do ứng dụng tự biên soạn.",
        "SUB_MATH",
        90,
        34,
        mathQuestions);

    await AddSampleExamIfMissingAsync(
        context,
        "EXAM_THPTQG_2025_ENGLISH_SAMPLE",
        "Đề mẫu cấu trúc THPTQG 2025 - Tiếng Anh",
        "40 câu trắc nghiệm. Câu hỏi lấy từ ngân hàng hiện có để tạo đề luyện tập; đề cũ được giữ nguyên.",
        "SUB_ENG",
        50,
        40,
        englishQuestionIds.Select(questionId => (questionId, 1)).ToList());

    var literatureQuestionIds = new[]
    {
        "SAMPLE_LIT_READING_2025_001",
        "SAMPLE_LIT_WRITING_001"
    };
    await AddSampleExamIfMissingAsync(
        context,
        "EXAM_THPTQG_2025_LITERATURE_SAMPLE",
        "Đề mẫu cấu trúc THPTQG 2025 - Ngữ văn",
        "Đề luyện tập ứng dụng gồm 4 lệnh đọc hiểu và 2 lệnh viết. Đây là dữ liệu mẫu, không phải số lượng câu hỏi do Bộ GDĐT quy định. Ngữ liệu, câu hỏi do ứng dụng tự biên soạn.",
        "SUB_LIT",
        120,
        6,
        new[]
        {
            (literatureQuestionIds[0], 1),
            (literatureQuestionIds[1], 2),
            ("SAMPLE_LIT_WRITING_002", 2)
        });
}

static async Task AddSampleExamIfMissingAsync(
    StudyAppContext context,
    string examId,
    string examName,
    string description,
    string subjectId,
    int durationMinutes,
    int totalPromptCount,
    IReadOnlyList<(string QuestionId, int PartNumber)> questionParts)
{
    var existingExam = await context.Exams
        .SingleOrDefaultAsync(exam => exam.ExamId == examId);
    if (existingExam != null)
    {
        existingExam.ExamName = examName;
        existingExam.Description = description;
        existingExam.Duration = durationMinutes;
        existingExam.TotalQuestions = totalPromptCount;
        await context.SaveChangesAsync();
        return;
    }

    var exam = new Exam
    {
        ExamId = examId,
        ExamName = examName,
        Description = description,
        Duration = durationMinutes,
        TotalQuestions = totalPromptCount,
        ScopeType = "SYSTEM",
        AccountId = "AC001",
        ExamType = "THPTQG_2025_SAMPLE",
        CreatedDate = DateTime.UtcNow,
        Status = 1,
        SubjectId = subjectId,
        ExamQuestions = questionParts
            .Select((item, index) => new ExamQuestion
            {
                ExamId = examId,
                QuestionId = item.QuestionId,
                QuestionOrder = index + 1,
                PartNumber = item.PartNumber
            })
            .ToList()
    };

    context.Exams.Add(exam);
    await context.SaveChangesAsync();
}

static UngDungOnThiAPI.Models.Entities.Answer SampleAnswer(
    string id,
    string content,
    string letter,
    bool isCorrect) => new()
{
    AnswerId = id,
    AnswerContent = content,
    AnswerLetter = letter,
    IsCorrect = isCorrect ? 1 : 0
};

