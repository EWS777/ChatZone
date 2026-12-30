using ChatZone.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ChatZone.Shared.Context.Configs;

public class GroupMemberEfConfig : IEntityTypeConfiguration<GroupMember>
{
    public void Configure(EntityTypeBuilder<GroupMember> builder)
    {
        builder.HasKey(x => new { x.IdChat, x.IdGroupMember });

        builder
            .HasOne(x => x.Person)
            .WithOne(x => x.GroupMember)
            .HasForeignKey<GroupMember>(x => x.IdGroupMember)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(x => x.GroupChat)
            .WithMany(x => x.GroupMembers)
            .HasForeignKey(x => x.IdChat)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .Property(x => x.IsAdmin)
            .IsRequired()
            .HasDefaultValue(false);

        // can be just one admin in group
        builder
            .HasIndex(x => x.IdChat)
            .IsUnique()
            .HasFilter("[IsAdmin] = 1");

        builder
            .Property(x => x.JoinedAt)
            .IsRequired();
        
        builder.ToTable(nameof(GroupMember));
    }
}