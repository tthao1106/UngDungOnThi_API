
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

var app = builder.Build();

// Cấu hình Swagger
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
