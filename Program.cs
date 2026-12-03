using CatchCast_Mist450.Data;
using CatchCast_Mist450.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

// Database (SQLite file "catchcast.db" in the project folder)
builder.Services.AddDbContext<CatchCastContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("CatchCastContext")
        ?? throw new InvalidOperationException("Connection string 'CatchCastContext' not found.")));

// NOAA web services. NOAA asks every app to identify itself: put your own email here.
builder.Services.AddHttpClient<NoaaService>(client =>
{
    client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "CatchCast/1.0 (MIST 450 student project; nsr00009@mix.wvu.edu)");
    client.Timeout = TimeSpan.FromSeconds(20);
});

var app = builder.Build();

// Create the database and add sample data the first time the app runs.
using (var scope = app.Services.CreateScope())
{
    SeedData.Initialize(scope.ServiceProvider);
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
