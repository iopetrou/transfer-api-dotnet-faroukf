using Microsoft.EntityFrameworkCore;
using TransferApi.Api.Domain;

namespace TransferApi.Api.Infrastructure.Persistence;

/// <summary>
/// EF Core context for the bank schema. Also the unit of work: everything a transfer touches is
/// tracked here and committed together.
/// </summary>
public sealed class BankDbContext(DbContextOptions<BankDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<Transaction> Transactions => Set<Transaction>();

    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Every decimal in the model is money, so route them all through the cents converter
        // rather than remembering to annotate each property.
        configurationBuilder.Properties<decimal>().HaveConversion<DecimalToCentsConverter>();

        // SQLite round-trips DateTime as text without a Kind, which silently turns UTC into
        // Unspecified and then into local time on the next comparison. Pin it back to UTC on read.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();

        configurationBuilder.Properties<string>().AreUnicode();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Account>(entity =>
        {
            entity.ToTable("accounts", table =>
            {
                // The last line of defence for the core invariant: no matter what bug or race
                // reaches the database, a balance can never go negative.
                table.HasCheckConstraint("chk_balance_non_negative", "balance >= 0");
                table.HasCheckConstraint(
                    "chk_account_status",
                    "status IN ('ACTIVE', 'SUSPENDED', 'CLOSED')");
            });

            entity.HasKey(a => a.AccountId);
            entity.Property(a => a.AccountId).HasColumnName("account_id").HasMaxLength(50);
            entity.Property(a => a.CustomerId).HasColumnName("customer_id").HasMaxLength(50).IsRequired();
            entity.Property(a => a.Balance).HasColumnName("balance").IsRequired();
            entity.Property(a => a.Currency).HasColumnName("currency").HasMaxLength(3).IsRequired();

            // Stored as upper-case text rather than an ordinal: readable in a SQL console and
            // stable if the enum members are ever reordered.
            entity.Property(a => a.Status)
                .HasColumnName("status")
                .HasMaxLength(20)
                .HasConversion(new UpperCaseEnumConverter<AccountStatus>())
                .IsRequired();

            entity.Property(a => a.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(a => a.UpdatedAt).HasColumnName("updated_at").IsRequired();

            // Optimistic-concurrency token. IsConcurrencyToken puts the original value into the
            // UPDATE's WHERE clause; the domain increments it on every balance change.
            entity.Property(a => a.Version)
                .HasColumnName("version")
                .IsConcurrencyToken()
                .IsRequired();

            entity.HasIndex(a => a.CustomerId).HasDatabaseName("idx_account_customer");
            entity.HasIndex(a => a.Status).HasDatabaseName("idx_account_status");
        });

        modelBuilder.Entity<Transaction>(entity =>
        {
            entity.ToTable("transactions", table =>
            {
                table.HasCheckConstraint("chk_amount_positive", "amount > 0");
                table.HasCheckConstraint("chk_transaction_status", "status IN ('COMPLETED', 'FAILED')");
            });

            entity.HasKey(t => t.TransactionId);
            entity.Property(t => t.TransactionId).HasColumnName("transaction_id").HasMaxLength(50);
            entity.Property(t => t.FromAccountId).HasColumnName("from_account_id").HasMaxLength(50).IsRequired();
            entity.Property(t => t.ToAccountId).HasColumnName("to_account_id").HasMaxLength(50).IsRequired();
            entity.Property(t => t.Amount).HasColumnName("amount").IsRequired();
            entity.Property(t => t.Currency).HasColumnName("currency").HasMaxLength(3).IsRequired();
            entity.Property(t => t.Description).HasColumnName("description").HasMaxLength(255);

            entity.Property(t => t.Status)
                .HasColumnName("status")
                .HasMaxLength(20)
                .HasConversion(new UpperCaseEnumConverter<TransferStatus>())
                .IsRequired();

            entity.Property(t => t.Timestamp).HasColumnName("timestamp").IsRequired();
            entity.Property(t => t.FromAccountBalance).HasColumnName("from_account_balance").IsRequired();
            entity.Property(t => t.ToAccountBalance).HasColumnName("to_account_balance").IsRequired();
            entity.Property(t => t.FailureReason).HasColumnName("failure_reason").HasMaxLength(500);

            // No navigation properties: a transaction is an immutable ledger row, and letting it
            // lazily pull mutable Account graphs into a locked write transaction invites surprises.
            entity.HasOne<Account>()
                .WithMany()
                .HasForeignKey(t => t.FromAccountId)
                .HasConstraintName("fk_from_account")
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<Account>()
                .WithMany()
                .HasForeignKey(t => t.ToAccountId)
                .HasConstraintName("fk_to_account")
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(t => t.FromAccountId).HasDatabaseName("idx_transaction_from_account");
            entity.HasIndex(t => t.ToAccountId).HasDatabaseName("idx_transaction_to_account");
            entity.HasIndex(t => t.Timestamp).HasDatabaseName("idx_transaction_timestamp");
        });

        modelBuilder.Entity<IdempotencyRecord>(entity =>
        {
            entity.ToTable("idempotency_keys");

            // One row per key.
            entity.HasKey(r => r.IdempotencyKey);
            entity.Property(r => r.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(200);
            entity.Property(r => r.RequestHash).HasColumnName("request_hash").HasMaxLength(64).IsRequired();
            entity.Property(r => r.TransactionId).HasColumnName("transaction_id").HasMaxLength(50).IsRequired();
            entity.Property(r => r.CreatedAt).HasColumnName("created_at").IsRequired();

            entity.HasOne<Transaction>()
                .WithMany()
                .HasForeignKey(r => r.TransactionId)
                .HasConstraintName("fk_idempotency_transaction")
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(r => r.CreatedAt).HasDatabaseName("idx_idempotency_created_at");
        });
    }
}
