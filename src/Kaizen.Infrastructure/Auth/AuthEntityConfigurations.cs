using Kaizen.Domain.Auth;
using Kaizen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kaizen.Infrastructure.Auth;

internal sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.HasIndex(account => account.Email).IsUnique();
        builder.Property(account => account.Id).ValueGeneratedNever();
        builder.Property(account => account.Status).HasConversion<SnakeCaseEnumConverter<AccountStatus>>();
    }
}

internal sealed class AccountIdentityConfiguration : IEntityTypeConfiguration<AccountIdentity>
{
    public void Configure(EntityTypeBuilder<AccountIdentity> builder)
    {
        // One account for each identity, and one identity of each provider for each account.
        builder.HasIndex(identity => new { identity.Provider, identity.Subject }).IsUnique();
        builder.HasIndex(identity => new { identity.AccountId, identity.Provider }).IsUnique();
        builder.HasOne<Account>().WithMany().HasForeignKey(identity => identity.AccountId);
        builder.Property(identity => identity.Id).ValueGeneratedNever();
        builder.Property(identity => identity.Provider).HasConversion<SnakeCaseEnumConverter<IdentityProvider>>();
    }
}

internal sealed class AuthChallengeConfiguration : IEntityTypeConfiguration<AuthChallenge>
{
    public void Configure(EntityTypeBuilder<AuthChallenge> builder)
    {
        builder.HasIndex(challenge => challenge.TokenHash).IsUnique();
        builder.HasIndex(challenge => challenge.ExpiresAt);

        // One link of each purpose works at a time, also with two instances of the API.
        builder.HasIndex(challenge => new { challenge.Email, challenge.Purpose })
            .IsUnique()
            .HasFilter("used_at IS NULL AND cancelled_at IS NULL");
        builder.Property(challenge => challenge.Id).ValueGeneratedNever();
        builder.Property(challenge => challenge.Purpose).HasConversion<SnakeCaseEnumConverter<ChallengePurpose>>();
    }
}

internal sealed class OwnerGrantConfiguration : IEntityTypeConfiguration<OwnerGrant>
{
    public void Configure(EntityTypeBuilder<OwnerGrant> builder)
    {
        builder.HasOne<Account>().WithMany().HasForeignKey(grant => grant.AccountId);
        builder.Property(grant => grant.Id).ValueGeneratedNever();
    }
}

internal sealed class AuthRateLimitConfiguration : IEntityTypeConfiguration<AuthRateLimit>
{
    public void Configure(EntityTypeBuilder<AuthRateLimit> builder)
    {
        builder.HasKey(counter => new { counter.Operation, counter.SubjectHash });
        builder.HasIndex(counter => counter.ExpiresAt);
    }
}

internal sealed class AuthSessionConfiguration : IEntityTypeConfiguration<AuthSession>
{
    public void Configure(EntityTypeBuilder<AuthSession> builder)
    {
        builder.HasIndex(session => session.TokenHash).IsUnique();
        builder.HasOne<Account>().WithMany().HasForeignKey(session => session.AccountId);
        builder.Property(session => session.Id).ValueGeneratedNever();
        builder.Property(session => session.Method).HasConversion<SnakeCaseEnumConverter<SignInMethod>>();
    }
}
