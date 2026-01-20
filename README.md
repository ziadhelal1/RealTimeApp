# 🚀 SignalR Pro Chat - Real-Time Communication System

A professional, full-stack real-time messaging platform built with **ASP.NET Core 8**, **SignalR**, and **Entity Framework Core**. This project demonstrates advanced WebSocket implementation featuring private messaging, dynamic group creation, and live user presence tracking.

---

## ✨ Key Features

### 1. 🌍 Public Global Chat
A shared space for all connected users to broadcast messages instantly. Features include:
* **System Notifications:** Alerts when chat history is loaded from the database.
* **Real-time Synchronization:** Messages appear instantly across all client windows.

### 2. 🔐 Private Messaging (1-to-1)
Direct, secure communication between users.
* **Dynamic Tabs:** Private chat windows open automatically when selecting an online user.
* **Persistent History:** Private conversations are saved and reloaded using EF Core.
* **Visual Distinction:** Clearly aligned message bubbles (Sender on right, Receiver on left).

### 3. 👥 Group Chat Rooms
Support for organized discussions through dynamic rooms.
* **On-the-fly Creation:** Join or create groups like "DevGroup" or "g01" instantly.
* **Isolated Channels:** Messages are only visible to members of the specific group.

### 4. ⌨️ Live Typing Indicators
Enhanced UX that shows "User is typing..." in both public and group chats, providing a modern, "live" feel.

### 5. 🟢 User Presence & Status
* **Online/Offline Tracking:** Real-time updates to the "Online Users" list.
* **Connection Management:** Automatic database updates when users connect or disconnect.

---

## 📸 System Preview

### 🌐 Public Global Chat
Instant real-time messaging for all connected users with automated chat history loading notifications.
![Public Chat Preview](./screenshots/public-chat.png)

### 📱 Real-Time Private Chat
Displays two-way synchronized messaging with smart message alignment (Sender vs Receiver).
![Private Chat Preview](./screenshots/private-chat.png)

### 👥 Group Collaboration & Typing Indicators
Shows group-specific messaging and the active typing status feature.
![Group Chat Preview](./screenshots/group-chat.png)

### 🌐 Presence Tracking
The "Online Now" dashboard for starting new private conversations.
![Online Users Preview](./screenshots/online-users.png)

---

## 🛠️ Technology Stack

* **Backend:** .NET 8 C# (SignalR Hubs, Web API)
* **Frontend:** Vanilla JavaScript, HTML5, CSS3 (Custom Flexbox Design)
* **ORM:** Entity Framework Core (Code First)
* **Database:** SQL Server
* **Logging:** Built-in .NET ILogger for connection tracking

---

## 🚀 Getting Started

### 1. Prerequisites
* [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
* SQL Server (LocalDB or Express)

### 2. Installation
1.  **Clone the repo:**
    ```bash
    git clone [https://github.com/YOUR_USERNAME/SignalRProject.git](https://github.com/YOUR_USERNAME/SignalRProject.git)
    ```
2.  **Update Connection String:** Modify `appsettings.json` with your local SQL Server details.
3.  **Apply Migrations:**
    ```bash
    dotnet ef database update
    ```
4.  **Run:**
    ```bash
    dotnet run
    ```

---
```text
## 📂 Project Structure
* Hubs/ChatHub.cs - Core SignalR logic (Registration, Groups, DMs).
* wwwroot/js/chat.js - Client-side event handling and UI updates.
* Models/ - Database entities (User, Message, Group, GroupMember).
* Context/ - EF Core Database Context.
```
---
## 🔮 Future Roadmap (Upcoming Features)

To make the system even more robust, the following features are planned for future releases:

* **📁 File & Image Sharing:** Support for sending images, documents, and voice notes in real-time using Cloudinary or Azure Blob Storage.
* **🔔 Push Notifications:** Integration with the Browser Notification API to alert users of new messages when the tab is inactive.
* **🔒 End-to-End Encryption:** Implementation of Signal Protocol for enhanced private messaging security.
* **📱 Mobile Responsiveness:** Optimizing the UI for a seamless experience on smartphones and tablets.
* **💬 Message Reactions:** Adding emojis and reactions to specific messages in both public and private chats.
* **🔍 Global Search:** A search engine to find specific messages or users within the chat history.
---
## 📝 License
This project is for educational purposes. Feel free to use it as a base for your own applications!

---
 
🤝 **Contact:** ziadhelal713@gmail.com
