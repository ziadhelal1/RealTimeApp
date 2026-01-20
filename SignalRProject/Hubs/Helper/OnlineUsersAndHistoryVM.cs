namespace SignalRProject.Hubs.Helper
{
    public class UserGroupsAndMessageHistory
    {
       
        public List<string> UserGroups { get; set; } = new();

        public List<MessageDto> MessageHistory { get; set; } = new();
    }
}
