using Hassa_Backend.Models.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Data
{
    public class AppData : IdentityDbContext<User, ApplicationRole, Guid>
    {
        public AppData(DbContextOptions<AppData> options) : base(options) { }


    }
}
