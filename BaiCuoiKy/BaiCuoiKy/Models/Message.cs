using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BaiCuoiKy.Models
{
    [Table("messages")]
    public class Message
    {
        [Key]
        [Column("id")]
        public int Id { get; set; }

        [Column("conversationid")]
        public int ConversationId { get; set; }

        [Column("sender")]
        [MaxLength(50)]
        public string Sender { get; set; } = string.Empty; // "user" hoặc "assistant"

        [Column("content")]
        public string Content { get; set; } = string.Empty;

        [Column("createdat")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Khóa ngoại liên kết ngược lại Conversation
        [ForeignKey("ConversationId")]
        public Conversation? Conversation { get; set; }
    }
}