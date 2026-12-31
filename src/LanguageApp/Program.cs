using LanguageApp;
using LanguageApp.Components;
using LanguageApp.Data;
using LanguageApp.Sentences;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents().AddInteractiveWebAssemblyComponents();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<AppDb>((services, options) =>
{
    var file = new SqliteConnectionStringBuilder(services.GetRequiredService<IConfiguration>().GetConnectionString("Database"));
    file.DataSource = Path.Combine(services.GetRequiredService<IHostEnvironment>().ContentRootPath, file.DataSource);
    options.UseSqlite(file.ConnectionString);
});

builder.Services.AddSentences();

var app = builder.Build();

if (app.Environment.IsDevelopment()) app.UseWebAssemblyDebugging();
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseWhen(c => !c.Request.Path.StartsWithSegments("/api"),
    pages => pages.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true));
app.UseHttpsRedirection();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapApi();
app.MapRazorComponents<App>()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(LanguageApp.Client._Imports).Assembly);

using (var scope = app.Services.CreateScope())
    await Starter.PrepareAsync(scope.ServiceProvider.GetRequiredService<AppDb>(), TimeProvider.System);

app.Run();
