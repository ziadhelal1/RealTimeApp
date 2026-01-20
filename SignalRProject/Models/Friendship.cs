namespace SignalRProject.Models
{
    public class Friendship
    {
        public int UserSenderId { get; set; }
        public int UserReceiverId { get; set; }
        public string Status { get; set; } // Accepted, Pending
    }
}
