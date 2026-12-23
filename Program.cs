using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OriyaCakes.Data;
using OriyaCakes.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();


builder.Services.AddDefaultIdentity<IdentityUser>(
    options => options.SignIn.RequireConfirmedAccount = false)
    .AddRoles<IdentityRole>()//����� ������ ������� ������� Identity
    .AddEntityFrameworkStores<ApplicationDbContext>(); 
builder.Services.AddControllersWithViews();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CartService>();
builder.Services.AddHttpClient<IAiShoppingService, ExternalAiShoppingService>()
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        // אילוץ חיבור דרך IPv4 תחילה כדי למנוע תקיעת Timeout ברשתות שבהן תעבורת IPv6 אינה זמינה
        ConnectCallback = async (context, cancellationToken) =>
        {
            var addresses = await Dns.GetHostAddressesAsync(
                context.DnsEndPoint.Host,
                AddressFamily.InterNetwork,
                cancellationToken);

            if (addresses.Length == 0)
            {
                addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, cancellationToken);
            }

            if (addresses.Length == 0)
            {
                throw new SocketException((int)SocketError.HostNotFound);
            }

            var socket = new Socket(addresses[0].AddressFamily, SocketType.Stream, ProtocolType.Tcp)
            {
                NoDelay = true
            };

            try
            {
                await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, cancellationToken);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }
    });
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(60);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseSession();

app.UseAuthentication();//	����� � �� ������?
app.UseAuthorization();//	����� � �� ���� ������ �����?

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapRazorPages();

using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider//���� �� �������� ������
        .GetRequiredService<RoleManager<IdentityRole>>();

    string[] roles = { "Administrator", "Customer" };

    foreach (var role in roles)
    {
        if (!await roleManager.RoleExistsAsync(role))
        {
            var result = await roleManager.CreateAsync(
                new IdentityRole(role));

            if (!result.Succeeded)
            {
                throw new Exception($"Failed to create role: {role}");
            }
        }
    }
    var userManager = scope.ServiceProvider
    .GetRequiredService<UserManager<IdentityUser>>();

    var adminEmail = builder.Configuration["AdminEmail"];

    if (app.Environment.IsDevelopment() &&
        !string.IsNullOrWhiteSpace(adminEmail))
    {
        var admin = await userManager.FindByEmailAsync(adminEmail);

        if (admin != null &&
            !await userManager.IsInRoleAsync(admin, "Administrator"))
        {
            var result = await userManager.AddToRoleAsync(
                admin, "Administrator");

            if (!result.Succeeded)
            {
                throw new Exception("Failed to assign admin role.");
            }
        }
    }

    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await ProductSeed.SeedAsync(dbContext);
}

app.Run();
