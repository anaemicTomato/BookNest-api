using BookNest.Data;
using BookNest.Mappings;
using BookNest.Middleware;
using BookNest.Repositories;
using BookNest.Repositories.Interfaces;
using BookNest.Services;
using BookNest.Settings;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using System.Security.Claims;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// SERVICES AREA
builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(o =>
        o.InvalidModelStateResponseFactory = _ => new BadRequestObjectResult(
            new { message = "The request was not valid. Check the fields and try again." }));

builder.Services.AddEndpointsApiExplorer();
builder.Services.Configure<LoanSettings>(builder.Configuration.GetSection("LoanSettings"));

// Repositories (SQL, models only)
builder.Services.AddScoped<IBookRepository, BookRepository>();
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IAdminRepository, AdminRepository>();
builder.Services.AddScoped<ILoanRepository, LoanRepository>();
builder.Services.AddScoped<IFineRepository, FineRepository>();
builder.Services.AddScoped<IReservationRepository, ReservationRepository>();
builder.Services.AddScoped<IStaffRepository, StaffRepository>();

// Mapster: the few places where a model and its DTO use different property names
MapsterConfig.Register();

// Services
builder.Services.AddScoped<LoanService>();
builder.Services.AddScoped<StaffAccountService>();
builder.Services.AddScoped<SettingsService>();
builder.Services.AddScoped<LoanRequestService>();
builder.Services.AddScoped<MemberAccountService>();
builder.Services.AddScoped<ActivityLogger>();

builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter your JWT token."
    });

    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});

builder.Services.AddSingleton<DatabaseConnection>();

// Register TokenService
builder.Services.AddScoped<TokenService>();

// JWT SETTINGS
var jwtSettings = builder.Configuration.GetSection("JwtSettings");
var secretKey = jwtSettings["SecretKey"]!;

// AUTHENTICATION
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme =
        JwtBearerDefaults.AuthenticationScheme;

    options.DefaultChallengeScheme =
        JwtBearerDefaults.AuthenticationScheme;

})
.AddJwtBearer(options =>
{
    // Preserve the original JWT claim names (sub, email, etc.)
    options.MapInboundClaims = false;

    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,

        ValidIssuer = jwtSettings["Issuer"],
        ValidAudience = jwtSettings["Audience"],

        IssuerSigningKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(secretKey)),

        // Identify the role claim inside the JWT
        RoleClaimType = ClaimTypes.Role,

        NameClaimType = ClaimTypes.Name
    };
});

// AUTHORIZATION
builder.Services.AddAuthorization();

var app = builder.Build();

// MIDDLEWARE AREA
app.UseMiddleware<ErrorHandlingMiddleware>();

app.UseSwagger();
app.UseSwaggerUI();

app.UseHttpsRedirection();

// IMPORTANT: Authentication must come before Authorization
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();