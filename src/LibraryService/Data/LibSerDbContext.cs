using LibraryService.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace LibraryService.Data;

public class LibSerDbContext : IdentityDbContext<ApplicationUser>
{
    public LibSerDbContext(DbContextOptions<LibSerDbContext> options) : base(options) {}
    
    public DbSet<Book> Books { get; set; }
}