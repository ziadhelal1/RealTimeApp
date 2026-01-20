namespace SignalRProject.Models
{
    public class Message
    {
        public int Id { get; set; }
        public string Body { get; set; } = null!;
        public DateTime SentAt { get; set; } = DateTime.Now;

        // Sender
        public int SenderId { get; set; }
        public User Sender { get; set; } = null!;

        // Group Message
        public int? GroupId { get; set; }
        public Group? Group { get; set; }

        // PrivateMessage
        public int? ReceiverId { get; set; }
        public User? Receiver { get; set; }
    }
}
