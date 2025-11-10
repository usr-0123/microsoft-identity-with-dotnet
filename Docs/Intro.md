Excellent — let’s build this step by step. You’ll end up with a **.NET 8-based microservice** for **Library Management**, with **authentication**, **SQL Server (MSSQL)**, and a clean, modular architecture that can scale into a full system (e.g., Catalog, Borrowing, User, etc.).

---

## 🏗️ High-Level Architecture

We’ll design one microservice, **LibraryService**, which will:

* Expose REST APIs for managing books and users.
* Use **JWT-based authentication** (via ASP.NET Identity + JWT).
* Connect to **SQL Server**.
* Be containerized (Docker).
* Follow **Clean Architecture** principles.

Later, you can add other microservices (like Notifications, Inventory, etc.) and connect them through a gateway (like YARP or Ocelot).

---

## 🧩 Step 1: Setup the Solution Structure

```bash
dotnet new sln -n LibraryManagement
mkdir src && cd src

# Web API project
dotnet new webapi -n LibraryService
cd LibraryService

# Add EF Core SQL Server + Identity + JWT packages
dotnet add package Microsoft.EntityFrameworkCore.SqlServer
dotnet add package Microsoft.EntityFrameworkCore.Tools
dotnet add package Microsoft.AspNetCore.Authentication.JwtBearer
dotnet add package Microsoft.AspNetCore.Identity.EntityFrameworkCore
dotnet add package Swashbuckle.AspNetCore
cd ../..

dotnet sln add src/LibraryService/LibraryService.csproj
```

---

## ⚙️ Step 2: Define the Domain Models

In `Models/Book.cs`:

```csharp
namespace LibraryService.Models;

public class Book
{
    public int Id { get; set; }
    public string Title { get; set; } = default!;
    public string Author { get; set; } = default!;
    public int YearPublished { get; set; }
    public bool IsAvailable { get; set; } = true;
}
```

In `Models/ApplicationUser.cs`:

```csharp
using Microsoft.AspNetCore.Identity;

namespace LibraryService.Models;

public class ApplicationUser : IdentityUser
{
    // You can add extra fields, e.g.:
    public string? FullName { get; set; }
}
```

---

## 🗄️ Step 3: Setup EF Core and Identity

In `Data/ApplicationDbContext.cs`:

```csharp
using LibraryService.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace LibraryService.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Book> Books => Set<Book>();
}
```

---

## 🔐 Step 4: Configure Authentication (JWT)

In `appsettings.json`, add a section:

```json
"Jwt": {
  "Key": "your_secret_key_here_very_long",
  "Issuer": "LibraryService",
  "Audience": "LibraryUsers"
},
"ConnectionStrings": {
  "DefaultConnection": "Server=localhost;Database=LibraryDb;User Id=sa;Password=Your_Password123;TrustServerCertificate=True;"
}
```

---

In `Program.cs`:

```csharp
using LibraryService.Data;
using LibraryService.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Add DbContext
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Add Identity
builder.Services.AddIdentity<ApplicationUser, IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

// JWT Authentication
var jwt = builder.Configuration.GetSection("Jwt");
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidIssuer = jwt["Issuer"],
        ValidAudience = jwt["Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt["Key"]!))
    };
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
```

---

## 👤 Step 5: Add Authentication Controller

In `Controllers/AuthController.cs`:

```csharp
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using LibraryService.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace LibraryService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IConfiguration _configuration;

    public AuthController(UserManager<ApplicationUser> userManager, IConfiguration configuration)
    {
        _userManager = userManager;
        _configuration = configuration;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterDto dto)
    {
        var user = new ApplicationUser { UserName = dto.Email, Email = dto.Email, FullName = dto.FullName };
        var result = await _userManager.CreateAsync(user, dto.Password);

        if (!result.Succeeded)
            return BadRequest(result.Errors);

        return Ok("User registered successfully");
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginDto dto)
    {
        var user = await _userManager.FindByEmailAsync(dto.Email);
        if (user == null || !await _userManager.CheckPasswordAsync(user, dto.Password))
            return Unauthorized();

        var token = GenerateJwtToken(user);
        return Ok(new { token });
    }

    private string GenerateJwtToken(ApplicationUser user)
    {
        var jwt = _configuration.GetSection("Jwt");
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id),
            new Claim(JwtRegisteredClaimNames.Email, user.Email!),
            new Claim("fullName", user.FullName ?? "")
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt["Key"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: jwt["Issuer"],
            audience: jwt["Audience"],
            claims: claims,
            expires: DateTime.Now.AddHours(3),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public record RegisterDto(string Email, string Password, string FullName);
public record LoginDto(string Email, string Password);
```

---

## 📚 Step 6: Book Controller (Protected)

In `Controllers/BooksController.cs`:

```csharp
using LibraryService.Data;
using LibraryService.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryService.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class BooksController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public BooksController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetBooks() => Ok(await _context.Books.ToListAsync());

    [HttpPost]
    public async Task<IActionResult> AddBook(Book book)
    {
        _context.Books.Add(book);
        await _context.SaveChangesAsync();
        return Ok(book);
    }
}
```

---

## 🐳 Step 7: Add Docker Support

In the project root (`LibraryService`), create a `Dockerfile`:

```Dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 80

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish "LibraryService.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "LibraryService.dll"]
```

Then add a `docker-compose.yml` for MSSQL + API:

```yaml
version: '3.8'
services:
  db:
    image: mcr.microsoft.com/mssql/server:2022-latest
    environment:
      SA_PASSWORD: "Your_Password123"
      ACCEPT_EULA: "Y"
    ports:
      - "1433:1433"
  libraryapi:
    build: ./src/LibraryService
    ports:
      - "5000:80"
    depends_on:
      - db
```

---

## 🚀 Step 8: Run and Test

```bash
docker-compose up --build
```

Then open:
🔗 `https://localhost:5000/swagger`

1. Register a user (`/api/Auth/register`)
2. Login to get a JWT token (`/api/Auth/login`)
3. Use the token in Swagger’s “Authorize” button
4. Access `/api/Books` endpoints

---

## 🧠 Next Steps

You can extend this microservice with:

* **Logging** (Serilog)
* **Health Checks**
* **Distributed Caching** (Redis)
* **Service Registry & Discovery** (Consul)
* **API Gateway** (YARP or Ocelot)
* **Message Bus** (RabbitMQ, Kafka) for inter-service communication.

---
