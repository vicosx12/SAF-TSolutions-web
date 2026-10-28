using Microsoft.EntityFrameworkCore;
using SAFTValidator.Domain;
using System.Security.Cryptography;
using System.Text;
namespace SAFTValidator.Infrastructure;
public sealed class ValidatorDbContext(DbContextOptions<ValidatorDbContext> options):DbContext(options)
{
 public DbSet<ValidationRun> Runs=>Set<ValidationRun>(); public DbSet<D394Row> D394Rows=>Set<D394Row>();
 protected override void OnModelCreating(ModelBuilder b)
 {
  b.Entity<ValidationRun>(e=>{e.ToTable("VALIDATION_RUN");e.HasKey(x=>x.Id);e.Property(x=>x.Id).HasColumnName("ID").HasConversion(v=>v.ToString("D"),v=>Guid.Parse(v));e.Property(x=>x.CreatedBy).HasColumnName("CREATED_BY").HasMaxLength(255);e.Property(x=>x.CreatedAtUtc).HasColumnName("CREATED_AT_UTC");});
  b.Entity<D394Row>(e=>{e.ToTable("D394_ROW");e.HasKey(x=>x.Id);e.Property(x=>x.Id).HasColumnName("ID").HasConversion(v=>v.ToString("D"),v=>Guid.Parse(v));e.Property(x=>x.RunId).HasColumnName("RUN_ID").HasConversion(v=>v.ToString("D"),v=>Guid.Parse(v));e.Property(x=>x.FunctionalKey).HasColumnName("FUNCTIONAL_KEY").HasMaxLength(512);e.Property(x=>x.FunctionalKeySha256).HasColumnName("FUNCTIONAL_KEY_SHA256").HasMaxLength(64).IsFixedLength();e.Property(x=>x.Tip).HasColumnName("TIP").HasMaxLength(8);e.Property(x=>x.BaseDeclared).HasColumnName("BASE_DECLARED");e.Property(x=>x.BaseCalculated).HasColumnName("BASE_CALCULATED");e.Property(x=>x.VatDeclared).HasColumnName("VAT_DECLARED");e.Property(x=>x.VatCalculated).HasColumnName("VAT_CALCULATED");e.Property(x=>x.Saft).HasColumnName("SAFT");e.HasIndex(x=>new{x.RunId,x.FunctionalKeySha256}).IsUnique().HasDatabaseName("UQ_D394_KEY_SHA");e.HasOne<ValidationRun>().WithMany().HasForeignKey(x=>x.RunId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_D394_RUN");});
 }
 public override int SaveChanges(bool acceptAllChangesOnSuccess){PopulateHashes();return base.SaveChanges(acceptAllChangesOnSuccess);}
 public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,CancellationToken ct=default){PopulateHashes();return base.SaveChangesAsync(acceptAllChangesOnSuccess,ct);}
 private void PopulateHashes(){foreach(var e in ChangeTracker.Entries<D394Row>().Where(x=>x.State is EntityState.Added or EntityState.Modified)){if(e.Entity.FunctionalKey.Length>512)throw new InvalidOperationException("FunctionalKey exceeds 512 characters.");e.Entity.FunctionalKeySha256=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(e.Entity.FunctionalKey)));}}
}