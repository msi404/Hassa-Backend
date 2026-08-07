using Hassa_Backend.Data;
using Hassa_Backend.Models.Entities.UserManagment;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Helpers;

public class DomainSeeder
{
    private readonly AppData _context;

    public DomainSeeder(AppData context) => _context = context;

    public async Task SeedAsync()
    {
        await SeedLocationsAsync();
    }

    private async Task SeedLocationsAsync()
    {
        if (await _context.Set<Province>().AnyAsync())
            return;

        var baghdad = new Province
        {
            Code = "BGD",
            Name = "بغداد",
            Regions = new List<Region>
            {
                new() { Name = "الكرخ", NameEn = "Karkh", Code = "BG-01" },
                new() { Name = "الرصافة", NameEn = "Rusafa", Code = "BG-02" },
                new() { Name = "الكاظمية", NameEn = "Kadhimiya", Code = "BG-03" }
            }
        };

        var basra = new Province
        {
            Code = "BAS",
            Name = "البصرة",
            Regions = new List<Region>
            {
                new() { Name = "المعقل", NameEn = "Maqal", Code = "BS-01" },
                new() { Name = "الجبيلة", NameEn = "Jubaila", Code = "BS-02" }
            }
        };

        var erbil = new Province
        {
            Code = "ARB",
            Name = "أربيل",
            Regions = new List<Region>
            {
                new() { Name = "المركز", NameEn = "Center", Code = "ER-01" },
                new() { Name = "عنكاوة", NameEn = "Ainkawa", Code = "ER-02" }
            }
        };

        _context.AddRange(baghdad, basra, erbil);
        await _context.SaveChangesAsync();
    }
}
