using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using SodaL_coursework.Data;
using SodaL_coursework.Services;

var builder = WebApplication.CreateBuilder(args);

// 1. Підключення до БД
// Спочатку спробуємо отримати рядок підключення для Render (ConnectionStrings__DefaultConnection)
// Якщо його немає (локально), беремо звичайний DefaultConnection
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required. Configure it through User Secrets or environment variables.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddDatabaseDeveloperPageExceptionFilter();
builder.Services.AddSingleton<ProductPricingService>();
builder.Services.AddScoped<CartPricingService>();
builder.Services.AddScoped<CatalogQueryService>();
builder.Services.AddScoped<ComparisonService>();

// 2. Identity
builder.Services.AddDefaultIdentity<IdentityUser>(options => options.SignIn.RequireConfirmedAccount = false)
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();

// 3. MVC
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");

// 4. Сесія
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

var app = builder.Build();

// Schema migrations are applied explicitly, outside normal application startup.
using (var scope = app.Services.CreateScope())
{
    await IdentityInitializer.InitializeAsync(scope.ServiceProvider);
}
// ========================================================

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    // HSTS потрібен тільки для продакшну, але Render сам це робить, тому можна залишити як є або прибрати
    app.UseHsts();
}

// HTTPS Redirection краще залишити тільки для локальної розробки,
// бо на Render це може викликати помилку "Loop", якщо неправильно налаштовано.
if (app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.UseSession();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapRazorPages();


// Перевіряємо, чи є змінна PORT (її дає Render)
var port = Environment.GetEnvironmentVariable("PORT");

if (!string.IsNullOrEmpty(port))
{
    // Якщо ми на Render - слухаємо порт 8080 (або той, що дав Render)
    app.Run("http://0.0.0.0:" + port);
}
else
{
    // Якщо ми вдома (Visual Studio) - працюємо як завжди (через launchSettings.json)
    app.Run();
}
// =============================
