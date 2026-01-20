using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SignalRProject.Context;
using SignalRProject.Hubs.Helper;
using SignalRProject.Models;

namespace SignalRProject.Hubs
{
    public class ChatHub : Hub
    {
        private readonly ChatDbContext _db;
        private readonly ILogger<ChatHub> _logger;

        // User tracking dictionaries
        private static readonly Dictionary<string, string> ConnectedUsers = new();
        private static readonly Dictionary<string, List<string>> UserGroups = new();

        public ChatHub(ChatDbContext db, ILogger<ChatHub> logger)
        {
            _db = db;
            _logger = logger;
        }

        // Handle user login
        public async Task<UserGroupsAndMessageHistory> Register(string username)
        {
            var userInDb = await _db.Users.FirstOrDefaultAsync(u => u.UserName == username);

            // Create or update user
            if (userInDb == null)
            {
                userInDb = new User
                {
                    UserName = username,
                    ConnectionId = Context.ConnectionId,
                    IsOnline = true,
                    ConnectedAt = DateTime.Now
                };
                _db.Users.Add(userInDb);
            }
            else
            {
                userInDb.IsOnline = true;
                userInDb.ConnectionId = Context.ConnectionId;
                userInDb.ConnectedAt = DateTime.Now;
            }
            await _db.SaveChangesAsync();

            // Track connection
            if (!ConnectedUsers.ContainsKey(Context.ConnectionId))
                ConnectedUsers.Add(Context.ConnectionId, username);

            // Get user groups
            var userGroups = await _db.GroupMembers
                .Where(gm => gm.User.UserName == username)
                .Select(gm => gm.Group.Name)
                .Distinct()
                .ToListAsync();

            // Get public history
            var history = await _db.Messages
                .Include(m => m.Sender)
                .Where(m => m.GroupId == null && m.ReceiverId == null)
                .OrderByDescending(m => m.SentAt)
                .Take(20)
                .OrderBy(m => m.SentAt)
                .Select(m => new MessageDto
                {
                    UserName = m.Sender.UserName,
                    Body = m.Body,
                    SentAt = m.SentAt.ToString("hh:mm:ss tt")
                })
                .ToListAsync();

            // Get online users
            var onlineUsers = await _db.Users
                .Where(u => u.IsOnline)
                .Select(u => u.UserName)
                .Distinct()
                .ToListAsync();

            _logger.LogInformation($"{username} connected");

            // Notify clients
            await Clients.Caller.SendAsync("Registered", username);
            await Clients.All.SendAsync("UserConnected", username);
            await Clients.All.SendAsync("OnlineUsers", onlineUsers);

            return new UserGroupsAndMessageHistory
            {
                MessageHistory = history,
                UserGroups = userGroups
            };
        }

        // Send public message
        public async Task Send(string userName, string body)
        {
            var user = await _db.Users.FirstOrDefaultAsync(u => u.UserName == userName);
            var sentAt = DateTime.Now;

            if (user == null) return;

            // Broadcast to others
            await Clients.Others.SendAsync("ReciveMessage", userName, body, sentAt.ToString("hh:mm:ss tt"));

            // Save to database
            var msg = new Message
            {
                SenderId = user.Id,
                Body = body,
                SentAt = sentAt
            };
            _db.Messages.Add(msg);
            await _db.SaveChangesAsync();
        }

        // Join chat group
        public async Task<List<MessageDto>> JoinGroup(string groupName, string username)
        {
            var group = await _db.Groups.FirstOrDefaultAsync(g => g.Name == groupName);
            var user = await _db.Users.FirstOrDefaultAsync(u => u.UserName == username);

            // Create group if new
            if (group == null)
            {
                group = new Group { Name = groupName, CreatedAt = DateTime.Now };
                _db.Groups.Add(group);
                await _db.SaveChangesAsync();
            }

            // Add user to group
            var isMember = await _db.GroupMembers.AnyAsync(gm => gm.UserId == user.Id && gm.GroupId == group.Id);
            if (!isMember && user != null)
            {
                _db.GroupMembers.Add(new GroupMember
                {
                    UserId = user.Id,
                    GroupId = group.Id,
                    JoinedAt = DateTime.Now
                });
                await _db.SaveChangesAsync();
            }

            // SignalR group join
            await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
            await Clients.OthersInGroup(groupName).SendAsync("NewMemberJoin", username, groupName);

            // Get group history
            return await _db.Messages
                .Include(m => m.Sender)
                .Where(m => m.GroupId == group.Id)
                .OrderByDescending(m => m.SentAt)
                .Take(20)
                .OrderBy(m => m.SentAt)
                .Select(m => new MessageDto
                {
                    UserName = m.Sender.UserName,
                    Body = m.Body,
                    SentAt = m.SentAt.ToString("hh:mm:ss tt")
                })
                .ToListAsync();
        }

        // Send group message
        public async Task SendToGroup(string groupName, string userName, string body)
        {
            var group = await _db.Groups.FirstOrDefaultAsync(g => g.Name == groupName);
            var user = await _db.Users.FirstOrDefaultAsync(u => u.UserName == userName);

            if (group == null || user == null) return;

            // Save group message
            var msg = new Message
            {
                SenderId = user.Id,
                Body = body,
                GroupId = group.Id,
                SentAt = DateTime.Now
            };

            _db.Messages.Add(msg);
            await _db.SaveChangesAsync();

            // Notify group members
            await Clients.OthersInGroup(groupName).SendAsync("ReciveMessageFromGroup", userName, body, msg.SentAt.ToString("hh:mm:ss tt"), groupName);
        }

        // Send private message
        public async Task SendPrivateMessage(string receiverName, string message)
        {
            if (!ConnectedUsers.TryGetValue(Context.ConnectionId, out var senderName)) return;

            var sender = await _db.Users.FirstOrDefaultAsync(u => u.UserName == senderName);
            var receiver = await _db.Users.FirstOrDefaultAsync(u => u.UserName == receiverName);

            if (receiver != null && sender != null)
            {
                var sentAt = DateTime.Now;

                // Save private message
                var msg = new Message
                {
                    SenderId = sender.Id,
                    ReceiverId = receiver.Id,
                    Body = message,
                    SentAt = sentAt
                };

                _db.Messages.Add(msg);
                await _db.SaveChangesAsync();

                // Send to receiver
                await Clients.Client(receiver.ConnectionId).SendAsync("ReceivePrivateMessage", senderName, message, sentAt.ToString("hh:mm:ss tt"));
            }
        }

        // Handle user disconnect
        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            if (ConnectedUsers.TryGetValue(Context.ConnectionId, out var username))
            {
                ConnectedUsers.Remove(Context.ConnectionId);

                // Set user offline
                var userConn = _db.Users.FirstOrDefault(u => u.ConnectionId == Context.ConnectionId);
                if (userConn != null)
                {
                    userConn.IsOnline = false;
                    await _db.SaveChangesAsync();
                }

                // Notify all users
                await Clients.All.SendAsync("UserDisconnected", username);
                var onlineUsers = await _db.Users
                    .Where(u => u.IsOnline)
                    .Select(u => u.UserName)
                    .Distinct()
                    .ToListAsync();
                await Clients.All.SendAsync("OnlineUsers", onlineUsers);
            }

            await base.OnDisconnectedAsync(exception);
        }

        // Start typing status
        public async Task StartTyping(string username, string groupName = null)
        {
            if (string.IsNullOrEmpty(groupName))
                await Clients.Others.SendAsync("UserTyping", username, null);
            else
                await Clients.OthersInGroup(groupName).SendAsync("UserTyping", username, groupName);
        }

        // Stop typing status
        public async Task StopTyping(string username, string groupName = null)
        {
            if (string.IsNullOrEmpty(groupName))
                await Clients.Others.SendAsync("UserStoppedTyping", username, null);
            else
                await Clients.OthersInGroup(groupName).SendAsync("UserStoppedTyping", username, groupName);
        }

        // Load private history
        public async Task<List<MessageDto>> GetPrivateHistory(string otherUser)
        {
            if (!ConnectedUsers.TryGetValue(Context.ConnectionId, out var currentUserName))
                return new List<MessageDto>();

            return await _db.Messages
                .Where(m => (m.Sender.UserName == currentUserName && m.Receiver.UserName == otherUser) ||
                            (m.Sender.UserName == otherUser && m.Receiver.UserName == currentUserName))
                .OrderBy(m => m.SentAt)
                .Select(m => new MessageDto
                {
                    UserName = m.Sender.UserName,
                    Body = m.Body,
                    SentAt = m.SentAt.ToString("hh:mm:ss tt")
                })
                .ToListAsync();
        }
    }
}