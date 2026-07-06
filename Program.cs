using AspNetCoreRateLimit;
using Hassa_Backend.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureCors();
builder.Services.ConfigureIisIntegration();
builder.Services.ConfigureMediator();
//builder.Services.ConfigureResponseCaching();
//builder.Services.ConfigureHttpCacheHeaders();
builder.Services.ConfigureDependencyInjection();
builder.Services.ConfigureMapper();
builder.Services.ConfigureSqlConnection(builder.Configuration.GetDefaultConnectionString());
builder.Services.AddMemoryCache();
builder.Services.ConfigureRateLimitingOptions();
builder.Services.AddAuthentication();
builder.Services.ConfigureIdentity();
builder.Services.AddHttpContextAccessor();
builder.Services.AddControllers();
builder.Services.AddOpenApi();
var app = builder.Build();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
app.UseIpRateLimiting();
app.UseCors("CorsPolicy");
//app.UseResponseCaching();
//app.UseHttpCacheHeaders();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();