using CampusCare;
using Microsoft.EntityFrameworkCore;

public sealed class CampusDb(DbContextOptions<CampusDb> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Complaint> Complaints => Set<Complaint>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Knowledge> Documents => Set<Knowledge>();
    public DbSet<Notice> Notices => Set<Notice>();
    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<ResidentProfile>().HasKey(row => row.StudentId);
        model.Entity<ResidentProfile>().HasOne<User>().WithOne().HasForeignKey<ResidentProfile>(row => row.StudentId);
        model.Entity<ResidencePass>().HasOne<User>().WithMany().HasForeignKey(row => row.StudentId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ResidencePass>().HasOne<Hostel>().WithMany().HasForeignKey(row => row.HostelId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ResidencePass>().Property(row => row.Status).IsConcurrencyToken();
        model.Entity<RoomLog>().HasOne<ResidenceRoom>().WithMany().HasForeignKey(row => row.RoomId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<RoomLog>().HasOne<ResidenceRoom>().WithMany().HasForeignKey(row => row.DestinationId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<RoomLog>().HasOne<Allocation>().WithMany().HasForeignKey(row => row.AllocationId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<RoomLog>().HasOne<User>().WithMany().HasForeignKey(row => row.ActorId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<FeeStructure>().Property(row => row.Amount).HasPrecision(12, 2);
        model.Entity<FeeInvoice>().Property(row => row.Amount).HasPrecision(12, 2);
        model.Entity<FeeInvoice>().Property(row => row.Discount).HasPrecision(12, 2);
        model.Entity<FeeInvoice>().Property(row => row.Fine).HasPrecision(12, 2);
        model.Entity<FeeInvoice>().Property(row => row.Collected).HasPrecision(12, 2);
        model.Entity<FeePayment>().Property(row => row.Amount).HasPrecision(12, 2);
        model.Entity<FeeStructure>().HasIndex(fee => fee.Name).IsUnique();
        model.Entity<FeeInvoice>().HasIndex(invoice => new { invoice.StudentId, invoice.FeeStructureId, invoice.Period }).IsUnique();
        model.Entity<FeeInvoice>().HasOne<User>().WithMany().HasForeignKey(invoice => invoice.StudentId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<FeeInvoice>().HasOne<FeeStructure>().WithMany().HasForeignKey(invoice => invoice.FeeStructureId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<FeeInvoice>().Property(invoice => invoice.Version).IsConcurrencyToken();
        model.Entity<FeePayment>().HasIndex(payment => payment.Reference).IsUnique();
        model.Entity<FeePayment>().HasOne<User>().WithMany().HasForeignKey(payment => payment.ReviewedBy).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Hostel>().Property(row => row.ResidenceType).HasDefaultValue("General");
        model.Entity<Hostel>().Property(row => row.Policy).HasDefaultValue("");
        model.Entity<ResidenceRoom>().Property(row => row.Building).HasDefaultValue("");
        model.Entity<ResidenceRoom>().Property(row => row.Floor).HasDefaultValue("");
        model.Entity<ResidenceRoom>().Property(row => row.RoomType).HasDefaultValue("");
        model.Entity<Hostel>().HasIndex(h => h.Code).IsUnique();
        model.Entity<Hostel>().HasOne<User>().WithMany().HasForeignKey(h => h.WardenId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ResidenceRoom>().HasIndex(r => new { r.HostelId, r.Number }).IsUnique();
        model.Entity<ResidenceRoom>().HasOne<Hostel>().WithMany().HasForeignKey(r => r.HostelId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ResidenceRoom>().Property(r => r.Version).IsConcurrencyToken();
        model.Entity<Allocation>().HasOne<ResidenceRoom>().WithMany().HasForeignKey(a => a.RoomId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Allocation>().HasOne<User>().WithMany().HasForeignKey(a => a.StudentId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Allocation>().Property(a => a.RoomId).IsConcurrencyToken();
        model.Entity<Allocation>().Property(a => a.Status).IsConcurrencyToken();
        model.Entity<Allocation>().HasIndex(a => a.StudentId).IsUnique().HasFilter("\"Status\" IN ('Pending', 'Active')");
        model.Entity<Bulletin>().HasOne<Hostel>().WithMany().HasForeignKey(b => b.HostelId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<User>().HasIndex(x => x.Email).IsUnique();
        model.Entity<Complaint>().HasOne<User>().WithMany().HasForeignKey(x => x.StudentId);
        model.Entity<Complaint>().HasOne<User>().WithMany().HasForeignKey(x => x.StaffId);
        model.Entity<Complaint>().HasOne<Category>().WithMany().HasForeignKey(x => x.Category);
        model.Entity<Notice>().HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
    }
}
