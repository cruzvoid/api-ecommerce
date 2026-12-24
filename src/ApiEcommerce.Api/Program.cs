using System.Text;
using ApiEcommerce.Api.Constants;
using ApiEcommerce.Api.Data;
using ApiEcommerce.Api.Models;
using ApiEcommerce.Api.OpenApiTransformers;
using ApiEcommerce.Api.Repository;
using ApiEcommerce.Api.Repository.IRepository;
using Asp.Versioning;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

// UseStaticFiles only serves wwwroot if it exists at startup
Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "ProductsImages"));

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var dbConnectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(dbConnectionString));

builder.Services.AddResponseCaching(options =>
{
	options.MaximumBodySize = 1024 * 1024; // 1 MB
	options.UseCaseSensitivePaths = true;
});

builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddAutoMapper(typeof(Program).Assembly);

builder.Services.AddIdentity<ApplicationUser, IdentityRole>()
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

var secretKey = builder.Configuration.GetValue<string>("ApiSettings:SecretKey");
if (string.IsNullOrEmpty(secretKey))
{
	throw new InvalidOperationException("SecretKey won't configure");
}

/*
	Registering the authentication service
	- A "scheme" is a way of identifying users: cookies, JWT, Google and so on.
	- This says: "By default, identify people with JWT Bearer tokens."
*/
builder.Services.AddAuthentication(options =>
{
	// Authenticate Scheme : how to read who the user is from the request
	options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
	// Challenge Scheme: what to do when someone isn't logged in. For JWT, the answer is 401 Unauthorized.
	options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer(options => // Configuring the JWT checks
{
	options.RequireHttpsMetadata = false; // allow plain http (fine for local dev only)
	options.SaveToken = true; // keep the raw token available later in the request
	options.TokenValidationParameters = new TokenValidationParameters
	{
		ValidateIssuerSigningKey = true, // Check the signature
		IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey)),
		ValidateIssuer = false, // "Issuer" don't check who created the token (for example "ApiEcommerce")
		ValidateAudience = false // "Audience don't check who the token is meant for (for example "ApiEcommerce-clients")
	};
});

builder.Services.AddControllers(option =>
{
	option.CacheProfiles.Add(CacheProfiles.Default10, CacheProfiles.Profile10);
	option.CacheProfiles.Add(CacheProfiles.Default20, CacheProfiles.Profile20);
}
);

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
// One OpenAPI document per API version. Each one only includes the endpoints
// whose group name ("v1", "v2", from GroupNameFormat below) matches it.
// /openapi/v1.json
builder.Services.AddOpenApi("v1", options =>
{
	options.AddDocumentTransformer((document, context, cancellationToken) =>
	{
		// General API info shown at the top of Swagger UI
		document.Info = new OpenApiInfo
		{
			Version = "v1",
			Title = "API Ecommerce",
			Description = "API para gestionar productos y usuarios",
			TermsOfService = new Uri("http://example.com/terms"),
			Contact = new OpenApiContact
			{
				Name = "API Ecommerce Support",
				Url = new Uri("http://example.com/contact")
			},
			License = new OpenApiLicense
			{
				Name = "Licencia de uso",
				Url = new Uri("http://example.com/license")
			}
		};
		return Task.CompletedTask;
	});
	options.AddDocumentTransformer<BearerSecurityTransformer>();
	options.AddOperationTransformer<ObsoleteOperationTransformer>();
});

// /openapi/v2.json
builder.Services.AddOpenApi("v2", options =>
{
	options.AddDocumentTransformer((document, context, cancellationToken) =>
	{
		// General API info shown at the top of Swagger UI
		document.Info = new OpenApiInfo
		{
			Version = "v2",
			Title = "API Ecommerce V2",
			Description = "API para gestionar productos y usuarios",
			TermsOfService = new Uri("http://example.com/terms"),
			Contact = new OpenApiContact
			{
				Name = "API Ecommerce Support",
				Url = new Uri("http://example.com/contact")
			},
			License = new OpenApiLicense
			{
				Name = "Licencia de uso",
				Url = new Uri("http://example.com/license")
			}
		};
		return Task.CompletedTask;
	});
	options.AddDocumentTransformer<BearerSecurityTransformer>();
	options.AddOperationTransformer<ObsoleteOperationTransformer>();
});

// Versioning
var apiVersioningBuilder = builder.Services.AddApiVersioning(option =>
{
	option.AssumeDefaultVersionWhenUnspecified = true;
	option.DefaultApiVersion = new ApiVersion(1, 0);
	option.ReportApiVersions = true;
	// option.ApiVersionReader = ApiVersionReader.Combine(new QueryStringApiVersionReader("api-version")); //?api-version
});
apiVersioningBuilder.AddApiExplorer(option =>
{
	option.GroupNameFormat = "'v'VVV"; // v1,v2,v3...
	option.SubstituteApiVersionInUrl = true; // api/v{version}/products
});

// CORS
builder.Services.AddCors(options =>
{
	options.AddPolicy(PolicyNames.AllowSpecificOrigin,
		policy =>
		{
			policy.WithOrigins("*").AllowAnyMethod().AllowAnyHeader();
		}
	);
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
	app.MapOpenApi();
	app.UseSwaggerUI(options =>
	{
		options.SwaggerEndpoint("/openapi/v1.json", "v1");
		options.SwaggerEndpoint("/openapi/v2.json", "v2");
		options.EnablePersistAuthorization();
	});
}

app.UseStaticFiles();

app.UseHttpsRedirection();

app.UseCors(PolicyNames.AllowSpecificOrigin);

app.UseResponseCaching();

app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

app.Run();
