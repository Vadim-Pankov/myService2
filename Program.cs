using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.OpenApi.Models;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

var LogsPath = builder.Configuration["FileSettings:LogsPath"];

if (string.IsNullOrEmpty(LogsPath))
{
    Log.Error("Port not found in configuration");
    LogsPath = "/home/vadim/programming";
}

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.Console()
    .WriteTo.File(LogsPath)
    .CreateLogger();

builder.Host.UseSerilog();

var port = builder.Configuration["WebHostSettings:WebHostPort"];
if (string.IsNullOrEmpty(port))
{
    Log.Error("Port not found in configuration");
    port = "http://localhost:5000";
}
builder.WebHost.UseUrls(port);
builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.WriteIndented = true);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "My Service 2",
        Version = "v1",
        Description = "API для работы с PostgreSQL"
    });
});

var app = builder.Build();

Log.Information("The service is running on port 5282");

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "My API V1");
});


app.MapControllers();
app.Run();


//задание 1
[ApiController]
[Route("api/[controller]")]
public class FileController: ControllerBase
{
    private string? path;
    private string? connectionString;
    [HttpPost("process")]
    public async Task<IActionResult> FileToDatabase(IConfiguration configuration)
    {
        Log.Information("The \"FileToDatabase\" method has been launched");
        path = configuration["FileSettings:FilePath"];
        if (!System.IO.File.Exists(path))
        {
            Log.Warning("File not found");
            return NotFound("Файл не найден");
        }
        try
        {
            var lines = (await System.IO.File.ReadAllLinesAsync(path)).ToList();
            if (lines.Count == 0) return NotFound("Файл пуст");
            string firstline = lines[0];
            lines.RemoveAt(0);
            await System.IO.File.WriteAllLinesAsync(path, lines); 
            connectionString = configuration["ConnectionStrings:PostgresDb"];
            if (string.IsNullOrEmpty(connectionString))
            {
                Log.Error("Connection string \"PostgresDb\" not found in configuration");
                return StatusCode(500, new { error = "Ошибка конфигурации сервера" });
            }
            await using var dataSource = NpgsqlDataSource.Create(connectionString);
            await using var connection = await dataSource.OpenConnectionAsync();
            string sql = "INSERT INTO public.table1 (now, content) VALUES (@now, @str)";
            await using var command = new NpgsqlCommand(sql, connection);
            command.Parameters.AddWithValue("@str", firstline);
            command.Parameters.AddWithValue("@now", DateTime.Now);
            int rowsAffected = await command.ExecuteNonQueryAsync();
            Log.Information("Data was successfully read from the file and written to the database.");
            return Ok(new 
            { 
                message = "Строка успешно записана в базу данных", 
                firstline = firstline, 
                rowsAffected = rowsAffected
            });
        }
        catch (FileNotFoundException)
        {
            Log.Warning("File not found");
            return NotFound("Файл не найден");
        }
        catch (PostgresException ex)
        {
            Log.Error(ex, "PostgreSQL error when inserting data");
            return StatusCode(500, new { error = $"Ошибка PostgreSQL: {ex.MessageText}" });
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Unexpected error");
            return StatusCode(500, new { error = ex.Message });
        }
    }
}

public class InsertRequestDTO
{
    public DateTime? NowTime { get; set; } 
    public string? Content { get; set; }
}

//задание 2
[ApiController]
[Route("api/[controller]")]
public class DatabaseController: ControllerBase
{
    private string? connectionString;
    [HttpPost("inserttxt")]
    public async Task<IActionResult> Inserttxt([FromBody] InsertRequestDTO requestDTO, IConfiguration configuration)
    {
        Log.Information("The \"Inserttxt\" method has been launched");
        if ((requestDTO == null) || (requestDTO.Content == null) || (requestDTO.NowTime == null))
        {
            Log.Warning("Request rejected: one of the fields is null");
            return BadRequest("Содержимое не может быть пустым");
        }

        connectionString = configuration["ConnectionStrings:PostgresDb"];
        if (string.IsNullOrEmpty(connectionString))
        {
            Log.Error("Connection string \"PostgresDb\" not found in configuration");
            return StatusCode(500, new { error = "Ошибка конфигурации сервера" });
        }
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var connection = await dataSource.OpenConnectionAsync();
        string sql = "INSERT INTO public.table1 (now, content) VALUES (@now, @str)";
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("@str", requestDTO.Content);
        command.Parameters.AddWithValue("@now", requestDTO.NowTime);
        int rowsAffected = await command.ExecuteNonQueryAsync();
        Log.Information("Data written successfully");
        return Ok(new { message = "Успешно", rowsAffected = rowsAffected});
    }
}
