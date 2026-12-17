using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Configurations;

public sealed class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> b)
    {
        b.ToTable("Messages");
        // Holds v1:<keyId>:<base64(nonce|ciphertext|tag)>, not the text: no length cap at the column
        // (Message.MaxLength is enforced on the plaintext before encryption). MySQL maps it to longtext.
        b.Property(x => x.Content).IsRequired();
        // Cursor pages read by sequence; the unique index also rejects two messages taking the same number.
        b.HasIndex(x => new { x.ConversationId, x.Sequence }).IsUnique();
        // Unread counts: messages of others newer than the participant's LastReadAt.
        b.HasIndex(x => new { x.ConversationId, x.CreatedAt });
        b.HasOne<Conversation>().WithMany().HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Cascade);
    }
}
