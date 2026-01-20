namespace SignalRProject.Models
{
    public class User
    {
        public int Id { get; set; }
        public string UserName { get; set; } = null!;
        public string ConnectionId { get; set; } = null!;
        public bool IsOnline { get; set; } = true;
        public DateTime ConnectedAt { get; set; } = DateTime.UtcNow;

        //Relations 
        public ICollection<GroupMember> JoinedGroups { get; set; } = new List<GroupMember>();

        // Sendin and Recive Messages 
        public ICollection<Message> SentMessages { get; set; } = new List<Message>();
        public ICollection<Message> ReceivedMessages { get; set; } = new List<Message>();
    }
}
