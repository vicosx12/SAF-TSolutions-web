using Microsoft.EntityFrameworkCore;using SAFTValidator.Domain;
namespace SAFTValidator.Infrastructure;
public sealed class ValidatorDbContext(DbContextOptions<ValidatorDbContext> options):DbContext(options)
{
 public DbSet<ValidationRun> Runs=>Set<ValidationRun>(); public DbSet<D394Row> D394Rows=>Set<D394Row>();
 protected override void OnModelCreating(ModelBuilder b){b.Entity<ValidationRun>(e=>{e.ToTable("VALIDATION_RUN");e.HasKey(x=>x.Id);e.Property(x=>x.CreatedBy).HasMaxLength(255);});b.Entity<D394Row>(e=>{e.ToTable("D394_ROW");e.HasKey(x=>x.Id);e.HasIndex(x=>new{x.RunId,x.FunctionalKey}).IsUnique();e.Property(x=>x.FunctionalKey).HasMaxLength(512);e.Property(x=>x.Tip).HasMaxLength(8);});}
}
