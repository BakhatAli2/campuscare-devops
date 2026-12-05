using CampusCare;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

public static class CampusStorage
{
    public static void Configure(IServiceCollection services, IConfiguration settings, bool development)
    {
        services.AddDbContext<CampusDb>(options =>
        {
            var connection = settings.GetConnectionString("Campus");
            if (connection is null && development)
                options.UseSqlite(settings["DemoDatabase"] ?? "Data Source=campuscare-residence.db");
            else
                options.UseNpgsql(connection ?? throw new InvalidOperationException("Set ConnectionStrings__Campus."));
        });
    }

    public static async Task Initialize(CampusDb db, IPasswordHasher<User> hasher, IConfiguration settings, bool development)
    {
        if (db.Database.IsNpgsql()) await db.Database.MigrateAsync();
        else
        {
            await db.Database.EnsureCreatedAsync();
            await SqliteFinanceUpgrade.Apply(db);
            await SqliteHostelUpgrade.Apply(db);
        }

        if (!await db.Categories.AnyAsync())
        {
            db.Categories.AddRange(new[] { "Plumbing", "Electrical", "Furniture", "Internet", "Other" }
                .Select(name => new Category { Name = name }));
            db.Documents.AddRange(
                new Knowledge { Text = "Water leaks: report plumbing leaks in CampusCare with the room number. For flooding or an immediate hazard, contact the warden directly." },
                new Knowledge { Text = "Maintenance access: arrange room access with the warden. Students should secure valuables before scheduled maintenance." });
        }
        if (development && !await db.Users.AnyAsync())
        {
            var demo = new[] { ("student", "Sara Ahmed", "Student"), ("staff", "Ali Khan", "Staff"), ("admin", "Campus Administrator", "Admin"), ("warden", "Ayesha Khan", "Warden") }
                .Select(x => new User { Email = x.Item1 + "@campuscare.test", Name = x.Item2, Role = x.Item3 }).ToArray();
            foreach (var user in demo) user.Hash = hasher.HashPassword(user, "CampusCare!2026");
            db.Users.AddRange(demo);
            var north = new Hostel { Code = "NORTH", Name = "North Residence", WardenId = demo[3].Id };
            var south = new Hostel { Code = "SOUTH", Name = "South Residence" };
            db.AddRange(north, south,
                new ResidenceRoom { HostelId = north.Id, Number = "B-214", Capacity = 2 },
                new ResidenceRoom { HostelId = north.Id, Number = "B-216", Capacity = 3 },
                new ResidenceRoom { HostelId = south.Id, Number = "C-317", Capacity = 2 },
                new Bulletin { Title = "Welcome to CampusCare", Body = "Browse available rooms and request a bed in the residence portal." });
            foreach (var seed in new[] { ("B-214", "Plumbing", "Leaking sink", "High"), ("A-109", "Electrical", "Ceiling light is flickering", "Medium"), ("C-317", "Internet", "Room Wi-Fi disconnects frequently", "Low") })
            {
                var complaint = new Complaint { StudentId = demo[0].Id, Room = seed.Item1, Category = seed.Item2, Description = seed.Item3, Priority = seed.Item4 };
                complaint.Record("Request submitted");
                if (seed.Item2 is "Electrical" or "Internet")
                {
                    complaint.StaffId = demo[1].Id;
                    complaint.Status = "Assigned";
                    complaint.Record("Technician assigned.");
                    complaint.Status = "In progress";
                    complaint.Record("Repair started.");
                }
                if (seed.Item2 == "Internet")
                {
                    complaint.Status = "Awaiting verification";
                    complaint.Record("Replaced the access point.");
                    complaint.Status = "Resolved";
                    complaint.Record("Repair verified.");
                }
                db.Complaints.Add(complaint);
            }
        }
        if (development)
        {
            foreach (var (email, name, role) in new[]
            {
                ("finance@campuscare.test", "Finance Officer", "Finance"),
                ("superadmin@campuscare.test", "System Administrator", "SuperAdmin")
            })
            {
                if (await db.Users.AnyAsync(user => user.Email == email)) continue;
                var user = new User { Email = email, Name = name, Role = role };
                user.Hash = hasher.HashPassword(user, "CampusCare!2026");
                db.Users.Add(user);
            }
        }
        await Bootstrap("BootstrapAdmin", "Campus Administrator", "Admin");
        await Bootstrap("BootstrapSuperAdmin", "System Administrator", "SuperAdmin");
        await db.SaveChangesAsync();

        async Task Bootstrap(string section, string name, string role)
        {
            var email = settings[$"{section}:Email"]?.Trim().ToLowerInvariant();
            var password = settings[$"{section}:Password"];
            if (string.IsNullOrWhiteSpace(email) || password is not { Length: >= 12 }) return;
            if (db.Users.Local.Any(user => user.Email == email) || await db.Users.AnyAsync(user => user.Email == email)) return;
            var user = new User { Email = email, Name = name, Role = role };
            user.Hash = hasher.HashPassword(user, password);
            db.Users.Add(user);
        }

    }
}
