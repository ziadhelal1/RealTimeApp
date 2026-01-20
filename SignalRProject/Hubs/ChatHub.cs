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

        
        private static readonly Dictionary<string, string> ConnectedUsers = new();
        
        private static readonly Dictionary<string, List<string>> UserGroups = new();

        public ChatHub(ChatDbContext db, ILogger<ChatHub> logger)
        {
            _db = db;
            _logger = logger;
        }

        // Register username when client connects
        public async Task<UserGroupsAndMessageHistory> Register(string username)
        {
            var userInDb = await _db.Users.FirstOrDefaultAsync(u => u.UserName == username);
            if (userInDb == null)
            {
                userInDb = new User {
                    UserName = username,
                    ConnectionId = Context.ConnectionId,
                    IsOnline = true ,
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
            //update Dict
            if (!ConnectedUsers.ContainsKey(Context.ConnectionId))
                ConnectedUsers.Add(Context.ConnectionId, username);


            //fetch data

            //1. fetch Groups Per user

            var userGroups = await _db.GroupMembers
            .Where(gm => gm.User.UserName==username) 
            .Select(gm => gm.Group.Name)
            .Distinct()
            .ToListAsync();
            // 2. Fetch Last 20 Public Messages 
            var history = await _db.Messages
                .Include(m=>m.Sender)
                .Where(m => m.GroupId == null)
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

            // 3.fetch online Users
            var onlineUsers = await _db.Users
                                .Where(u => u.IsOnline)
                                .Select(u => u.UserName)
                                .Distinct()
                                .ToListAsync();
            _logger.LogInformation($"{username} connected with {Context.ConnectionId}");


            await Clients.Caller.SendAsync("Registered", username);
            await Clients.All.SendAsync("UserConnected", username);
            await Clients.All.SendAsync("OnlineUsers", onlineUsers);
            return new UserGroupsAndMessageHistory
            {

                MessageHistory = history,
                UserGroups = userGroups
            };
        }

        public async Task Send(string userName, string body)
        {
            
            var user = await _db.Users.FirstOrDefaultAsync(u => u.UserName == userName);
            var sentAt = DateTime.Now;

            if (user == null) return;

            await Clients.Others.SendAsync("ReciveMessage", userName, body, sentAt.ToString("hh:mm:ss tt"));

            var msg = new Message
            {
                SenderId = user.Id,
                Body = body,
                SentAt = sentAt

            };
            _db.Messages.Add(msg);
            await _db.SaveChangesAsync();
        }

        public async Task<List<MessageDto>> JoinGroup(string groupName, string username)
        {
            // Check if group exists
            var group = await _db.Groups.FirstOrDefaultAsync(g => g.Name == groupName);
            var user = await _db.Users.FirstOrDefaultAsync(u => u.UserName == username);
            if (group == null)
            {
                group = new Group { Name = groupName, CreatedAt = DateTime.Now };
                _db.Groups.Add(group);
                await _db.SaveChangesAsync();
            }
            
            var isMember=await _db.GroupMembers.AnyAsync(gm=>gm.UserId==user.Id && gm.GroupId==group.Id);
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


            await Groups.AddToGroupAsync(Context.ConnectionId, groupName);

           
            await Clients.OthersInGroup(groupName).SendAsync("NewMemberJoin", username, groupName);
            var groupHistory = await _db.Messages
                .Include(m=>m.Sender)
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
            return groupHistory;
        }


        public async Task SendToGroup(string groupName, string userName, string body)
        {
            var group = await _db.Groups.FirstOrDefaultAsync(g => g.Name == groupName);
            var user = await _db.Users.FirstOrDefaultAsync(u => u.UserName == userName);
            if (group == null || user==null)
            {
                await Clients.Caller.SendAsync("Error", "Group does not exist");
                return;
            }

            var msg = new Message
            {
                SenderId = user.Id,
                Body = body,
                GroupId = group.Id,
                SentAt = DateTime.Now
            };

            _db.Messages.Add(msg);
            await _db.SaveChangesAsync();   

            await Clients.OthersInGroup(groupName).SendAsync("ReciveMessageFromGroup", userName, body,msg.SentAt.ToString("hh:mm:ss tt"),groupName);
        }

        public async Task SendPrivateMessage(string receiverName, string message)
        {
            // 1. Get the sender's username from our local dictionary
            if (!ConnectedUsers.TryGetValue(Context.ConnectionId, out var senderName)) return;

            // 2. Fetch sender and receiver from Database to get their IDs
            var sender = await _db.Users.FirstOrDefaultAsync(u => u.UserName == senderName);
            var receiver = await _db.Users.FirstOrDefaultAsync(u => u.UserName == receiverName);

            // 3. If the receiver exists, proceed with saving and sending
            if (receiver != null && sender != null)
            {
                var sentAt = DateTime.Now;

                // 4. save the private message to the Database
                var msg = new Message
                {
                    SenderId = sender.Id,
                    // link the message to the specific receiver
                    ReceiverId = receiver.Id, 
                    Body = message,
                    SentAt = sentAt
                };

                _db.Messages.Add(msg);
                await _db.SaveChangesAsync();

                // 5. Send the message ONLY to the receiver's specific ConnectionId
                // We also send it back to the Caller (sender) so it appears in their own chat window
                await Clients.Client(receiver.ConnectionId).SendAsync("ReceivePrivateMessage", senderName, message, sentAt.ToString("hh:mm:ss tt"));
               // await Clients.Caller.SendAsync("ReceivePrivateMessage", senderName, message, sentAt.ToString("hh:mm:ss tt"));
            }
            else
            {
                // Optional: Notify the sender if the receiver is not found or offline
                await Clients.Caller.SendAsync("Error", "User is not available.");
            }
        }


        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            if (ConnectedUsers.TryGetValue(Context.ConnectionId, out var username))
            {
                ConnectedUsers.Remove(Context.ConnectionId);
                UserGroups.Remove(Context.ConnectionId);

                // update DB
                var userConn = _db.Users
                                       .FirstOrDefault(u => u.ConnectionId == Context.ConnectionId);
                if (userConn != null)
                {
                    userConn.IsOnline = false;
                    await _db.SaveChangesAsync();
                }

                _logger.LogInformation($"{username} disconnected");
                await Clients.All.SendAsync("UserDisconnected", username);

                // Broadcast updated online users list to all clients
                var onlineUsers = await _db.Users
                                    .Where(u => u.IsOnline)
                                    .Select(u => u.UserName)
                                    .Distinct()
                                    .ToListAsync();
                await Clients.All.SendAsync("OnlineUsers", onlineUsers);
            }

            await base.OnDisconnectedAsync(exception);
        }

        // Optional: allow clients to request the current online users
        public async Task<List<string>> GetOnlineUsers()
        {
            return await _db.Users
                        .Where(u => u.IsOnline)
                        .Select(u => u.UserName)
                        .Distinct()
                        .ToListAsync();
        }


        public async Task StartTyping(string username, string groupName = null)
        {
            if (string.IsNullOrEmpty(groupName))
                await Clients.Others.SendAsync("UserTyping", username, null);
            else
                await Clients.OthersInGroup(groupName).SendAsync("UserTyping", username, groupName);
        }

        public async Task StopTyping(string username, string groupName = null)
        {
            if (string.IsNullOrEmpty(groupName))
                await Clients.Others.SendAsync("UserStoppedTyping", username, null);
            else
                await Clients.OthersInGroup(groupName).SendAsync("UserStoppedTyping", username, groupName);
        }
        public async Task<List<MessageDto>> GetPrivateHistory(string otherUser)
        {
            if (!ConnectedUsers.TryGetValue(Context.ConnectionId, out var currentUserName))
                return new List<MessageDto>();

          
            var history = await _db.Messages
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

            return history;
        }

    }
}
