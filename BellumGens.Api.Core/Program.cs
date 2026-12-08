using System;
using System.Globalization;
using System.Threading.RateLimiting;
#if SQLITE_PROVIDER
using System.Linq;
using System.Security.Cryptography;
using System.Text;
#endif
using BellumGens.Api.Core;
using BellumGens.Api.Core.Localization;
using BellumGens.Api.Core.Models;
using BellumGens.Api.Core.Providers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

string[] devCors = [
	"http://localhost:4200",
	"http://localhost:4000",
	"http://localhost:4201",
	"http://localhost:4001"
];

string[] prodCors = [
	"https://bellumgens.com",
	"https://www.bellumgens.com",
	"https://eb-league.com",
	"https://www.eb-league.com",
	"http://staging.bellumgens.com",
	"http://staging.eb-league.com"
];

var builder = WebApplication.CreateBuilder(args);

PublicClientId = builder.Configuration["publicClientId"];

builder.Services.AddDbContext<BellumGensDbContext>(options =>
{
#if SQLITE_PROVIDER
	if (string.Equals(builder.Configuration.GetValue<string>("Database:Provider"), "Sqlite", StringComparison.OrdinalIgnoreCase))
	{
		options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection"));
		return;
	}
#endif
	options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"));
});

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options => options.SignIn.RequireConfirmedAccount = true)
	.AddEntityFrameworkStores<BellumGensDbContext>()
	.AddDefaultTokenProviders()
	.AddErrorDescriber<ApiIdentityErrorDescriber>();

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<Dota2Cache>();

builder.Services.AddAuthentication("Cookies")
	.AddCookie(options =>
	{
		options.Cookie.HttpOnly = true;
		options.Cookie.SameSite = SameSiteMode.None;
		options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
		options.ExpireTimeSpan = TimeSpan.FromDays(14);
		options.SlidingExpiration = true;
	})
	.AddBattleNet(options =>
	{
		options.ClientId = builder.Configuration.GetValue<string>("battleNet:clientId");
		options.ClientSecret = builder.Configuration.GetValue<string>("battleNet:secret");
		options.Scope.Clear();
		options.Scope.Add("sc2.profile");
	})
	.AddTwitch(options =>
	{
		options.ClientId = builder.Configuration.GetValue<string>("twitch:clientId");
		options.ClientSecret = builder.Configuration.GetValue<string>("twitch:secret");
		options.CallbackPath = "/signin-twitch";
	})
	.AddSteam(options =>
	{
		options.ApplicationKey = builder.Configuration["steamApiKey"];
	});

builder.Services.ConfigureApplicationCookie(options =>
{
	options.Cookie.HttpOnly = true;
	options.Cookie.SameSite = SameSiteMode.None;
	options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
	options.ExpireTimeSpan = TimeSpan.FromDays(14);
	options.SlidingExpiration = true;
});

builder.Services.Configure<IdentityOptions>(options =>
{
	// Password settings.
	options.Password.RequireDigit = true;
	options.Password.RequireLowercase = true;
	options.Password.RequireNonAlphanumeric = true;
	options.Password.RequiredLength = 8;
	options.Password.RequiredUniqueChars = 1;

	// Lockout settings.
	options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
	options.Lockout.MaxFailedAccessAttempts = 5;
	options.Lockout.AllowedForNewUsers = true;

	// User settings.
	options.User.RequireUniqueEmail = false;
	options.User.AllowedUserNameCharacters = string.Empty;
});

builder.Services.AddSingleton<AppConfiguration>();
builder.Services.AddHttpClient<ISteamService, SteamServiceProvider>();
builder.Services.AddSingleton(_ => new BattleNetTokenCache(TimeProvider.System));
builder.Services.AddHttpClient<IBattleNetService, BattleNetServiceProvider>();
builder.Services.AddHttpClient<WebPush.IWebPushClient, WebPush.WebPushClient>();
builder.Services.AddScoped<INotificationService, NotificationsService>();
builder.Services.AddHttpContextAccessor();
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection(EmailOptions.Section));
builder.Services.AddSingleton(sp => GraphMailCredential.FromOptions(sp.GetRequiredService<IOptions<EmailOptions>>().Value));
builder.Services.AddHttpClient<IEmailService, EmailServiceProvider>(client => client.BaseAddress = new Uri(EmailServiceProvider.GraphBaseUrl));
builder.Services.AddSingleton<IBlobContainerProvider, ConfigurationBlobContainerProvider>();
builder.Services.AddScoped<IStorageService, StorageService>();

// Shop
builder.Services.Configure<ShopOptions>(builder.Configuration.GetSection(ShopOptions.Section));
builder.Services.Configure<RevolutOptions>(builder.Configuration.GetSection(RevolutOptions.Section));
builder.Services.AddHttpClient<IPaymentProvider, RevolutPaymentProvider>();
builder.Services.AddScoped<IShopSettingsService, ShopSettingsService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddHostedService<PaymentExpirySweeper>();

builder.Services.AddRateLimiter(options =>
{
	options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
	options.AddPolicy(ShopOptions.OrdersRateLimitPolicy, context =>
		RateLimitPartition.GetFixedWindowLimiter(
			context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
			_ => new FixedWindowRateLimiterOptions
			{
				PermitLimit = 10,
				Window = TimeSpan.FromMinutes(1),
				QueueLimit = 0
			}));
	// The Dota 2 profiles are public, and each uncached one costs many calls against the shared Steam API key
	options.AddPolicy(SteamServiceProvider.Dota2RateLimitPolicy, context =>
		RateLimitPartition.GetFixedWindowLimiter(
			context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
			_ => new FixedWindowRateLimiterOptions
			{
				PermitLimit = 20,
				Window = TimeSpan.FromMinutes(1),
				QueueLimit = 0
			}));
});

builder.Services.AddResponseCompression(options =>
{
	options.Providers.Add<BrotliCompressionProvider>();
	options.Providers.Add<GzipCompressionProvider>();
	options.EnableForHttps = true;
	options.MimeTypes =
	[
		// Default
		"text/plain",
		"text/css",
		"application/javascript",
		"text/html",
		"application/xml",
		"text/xml",
		"application/json",
		"text/json",
		// Custom
		"image/svg+xml",
		"application/font-woff2"
	];
});

builder.Services.AddControllers()
	.ConfigureApiBehaviorOptions(options =>
	{
		// Invalid models get the usual validation problem, with the code the client translates into its message.
		options.InvalidModelStateResponseFactory = context =>
		{
			ProblemDetailsFactory factory = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();
			ValidationProblemDetails problem = factory.CreateValidationProblemDetails(context.HttpContext, context.ModelState);
			problem.Extensions["code"] = ApiMessages.ValidationFailed.Code;
			return new BadRequestObjectResult(problem);
		};
	});
// builder.Services.AddOpenApiDocument();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
	app.UseDeveloperExceptionPage();

	//app.UseOpenApi();
	//app.UseSwaggerUi3();
}

using (var serviceScope = app.Services.CreateScope())
{
	var context = serviceScope.ServiceProvider.GetRequiredService<BellumGensDbContext>();
#if SQLITE_PROVIDER
	if (context.Database.IsSqlite())
	{
		// EnsureCurrentModel deletes the database when the model changes, so it must never touch a non-development database.
		if (!app.Environment.IsDevelopment())
		{
			throw new InvalidOperationException("The SQLite provider is only supported in the Development environment.");
		}
		SqliteDevelopmentDatabase.EnsureCurrentModel(context);
		SqliteDevelopmentDatabase.EnsureShopCatalog(context);
	}
	else
#endif
	{
		context.Database.Migrate();
	}
	ShopSettingsService.EnsureCreated(context, builder.Configuration);
}

app.UseHttpsRedirection();

if (app.Environment.IsDevelopment())
{
	app.UseCors(o => o.AllowAnyHeader()
						.AllowAnyMethod()
						.AllowCredentials()
						.WithOrigins(devCors));
}
else
{
	app.UseCors(o => o.AllowAnyHeader()
						.AllowAnyMethod()
						.AllowCredentials()
						.WithOrigins(prodCors));
}

// The front end sends the language it is built in as Accept-Language. It picks the UI culture, which is the language
// of the emails written during the request. The culture, which formats numbers and dates, stays the server's.
CultureInfo serverCulture = CultureInfo.CurrentCulture;
app.UseRequestLocalization(new RequestLocalizationOptions
{
	DefaultRequestCulture = new RequestCulture(serverCulture, CultureInfo.GetCultureInfo(SupportedLanguages.Default)),
	SupportedCultures = [serverCulture],
	SupportedUICultures = [.. SupportedLanguages.RequestCultures],
	RequestCultureProviders = [new AcceptLanguageHeaderRequestCultureProvider()]
});

app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();
app.UseResponseCompression();

app.MapControllers();

app.Run();

partial class Program
{
	internal static string PublicClientId { get; set; }
}

#if SQLITE_PROVIDER
internal static class SqliteDevelopmentDatabase
{
	/// <summary>Recreates the development SQLite database, losing local data, when its model schema changes.</summary>
	internal static void EnsureCurrentModel(BellumGensDbContext context)
	{
		var schemaHash = Convert.ToHexString(SHA256.HashData(
			Encoding.UTF8.GetBytes(context.Database.GenerateCreateScript())));
		var created = context.Database.EnsureCreated();
		var hasSchemaRecord = !created && context.Database.SqlQueryRaw<string>(
			"SELECT name AS Value FROM sqlite_master WHERE type = 'table' AND name = '__DevSchema'")
			.AsEnumerable().Any();

		if (!created && (!hasSchemaRecord || context.Database.SqlQueryRaw<string>(
				"SELECT Hash AS Value FROM \"__DevSchema\" LIMIT 1").AsEnumerable().FirstOrDefault() != schemaHash))
		{
			context.Database.EnsureDeleted();
			context.Database.EnsureCreated();
		}

		context.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS \"__DevSchema\" (\"Hash\" TEXT NOT NULL)");
		context.Database.ExecuteSqlRaw("DELETE FROM \"__DevSchema\"");
		context.Database.ExecuteSql($"INSERT INTO \"__DevSchema\" (\"Hash\") VALUES ({schemaHash})");
	}

	internal const string EBLeagueJerseySlug = "esports-business-league-jersey";

	/// <summary>
	/// Seeds the catalog that the SQL Server migrations create (see RestoreEBLeagueJersey), since the SQLite database
	/// is built from the model and never runs migrations. Only runs when the product is missing, so local edits survive restarts.
	/// </summary>
	internal static void EnsureShopCatalog(BellumGensDbContext context)
	{
		if (context.Products.Any(p => p.Slug == EBLeagueJerseySlug))
		{
			return;
		}

		var jersey = new Product
		{
			Name = "Esports Business League Jersey",
			Slug = EBLeagueJerseySlug,
			Description = "Limited edition Esports Business League jersey made of 100% breathable sportswear polyester with a high quality print.",
			Type = ProductType.Jersey,
			Brand = Brand.EBLeague,
			Price = 30.00m,
			ImageUrl = "https://eb-league.com/assets/wallpapers/jersey-front-back.webp",
			Active = true,
			SortOrder = 0
		};
		foreach (var cut in Enum.GetValues<JerseyCut>())
		{
			foreach (var size in Enum.GetValues<JerseySize>())
			{
				jersey.Variants.Add(new ProductVariant
				{
					Name = $"{cut} / {size}",
					Cut = cut,
					Size = size,
					Active = true,
					SortOrder = (int)cut * 10 + (int)size
				});
			}
		}
		context.Products.Add(jersey);
		context.SaveChanges();
	}
}
#endif
