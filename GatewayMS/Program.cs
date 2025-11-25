var builder = WebApplication.CreateBuilder(args);

// YARP Reverse Proxy
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

builder.Services.AddControllers();

// HttpClients para llamadas internas
builder.Services.AddHttpClient("AuthMS", client =>
{
    client.BaseAddress = new Uri("http://authms_api:8080");
    client.Timeout = TimeSpan.FromSeconds(30);
});

builder.Services.AddHttpClient("DirectoryMS", client =>
{
    client.BaseAddress = new Uri("http://directoryms_api:8080");
    client.Timeout = TimeSpan.FromSeconds(30);
});

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

app.UseCors("AllowAll");

app.MapControllers();

app.MapReverseProxy();

app.Run();