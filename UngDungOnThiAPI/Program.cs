using Microsoft.Extensions.FileProviders;
using Microsoft.EntityFrameworkCore;
using UngDungOnThiAPI.DataAccess;

var builder = WebApplication.CreateBuilder(args);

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

// Đăng ký Controllers và Swagger
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Cho phép Flutter (kể cả Flutter web) gọi API
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
    });
});

var app = builder.Build();

// Cấu hình Swagger
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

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

app.UseAuthorization();

app.MapControllers();

app.Run();
