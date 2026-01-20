// Tab Switching Logic
function openTab(evt, tabName) {
    console.log("Switching to tab:", tabName);
    let i, tabcontent, tablinks;

    // Hide all tabs
    tabcontent = document.getElementsByClassName("tab-content");
    for (i = 0; i < tabcontent.length; i++) {
        tabcontent[i].style.display = "none";
        tabcontent[i].classList.remove("active");
    }

    // Reset tab buttons
    tablinks = document.getElementsByClassName("tab-btn");
    for (i = 0; i < tablinks.length; i++) {
        tablinks[i].classList.remove("active");
    }

    // Show selected tab
    const targetTab = document.getElementById(tabName);
    if (targetTab) {
        targetTab.style.display = "flex";
        targetTab.classList.add("active");
    }

    // Handle button active state
    if (evt && evt.currentTarget) {
        evt.currentTarget.classList.add("active");
    } else {
        const btn = document.querySelector(`.tab-btn[onclick*="${tabName}"]`);
        if (btn) btn.classList.add("active");
    }
}

// SignalR Connection
document.addEventListener('DOMContentLoaded', function () {
    console.log("Chat JS Initialized.");

    // Build connection
    const proxyConnection = new signalR.HubConnectionBuilder()
        .withUrl("/chathub")
        .withAutomaticReconnect()
        .build();

    // UI Elements
    let typingTimer;
    const currentUserDisplay = document.getElementById("currentUserDisplay");
    const connStatus = document.getElementById("connStatus");
    const conversationUL = document.getElementById("conversation");
    const messageInput = document.getElementById("messageInp");
    const sendBtn = document.getElementById("sendMessageBtn");
    const groupNameInput = document.getElementById("groupNameInp");
    const joinGroupBtn = document.getElementById("joinGroupBtn");
    const joinedGroupsContainer = document.getElementById("joinedGroupsContainer");
    const onlineUsersListUI = document.getElementById("onlineUsersList");
    const doneTypingInterval = 3000;

    // Set username
    let userName = localStorage.getItem('chatUser');
    while (!userName || !userName.trim()) {
        userName = prompt("Enter your username").trim();
    }
    localStorage.setItem('chatUser', userName);
    currentUserDisplay.textContent = userName;

    // Public typing events
    messageInput.addEventListener('keyup', () => {
        clearTimeout(typingTimer);
        if (proxyConnection.state === signalR.HubConnectionState.Connected) {
            proxyConnection.invoke("StartTyping", userName, null).catch(err => console.error(err));
        }
        typingTimer = setTimeout(() => {
            if (proxyConnection.state === signalR.HubConnectionState.Connected) {
                proxyConnection.invoke("StopTyping", userName, null).catch(err => console.error(err));
            }
        }, doneTypingInterval);
    });

    // Group typing events
    document.addEventListener('keyup', (e) => {
        if (e.target && e.target.id.startsWith('input-')) {
            const currentGroupName = e.target.id.replace('input-', '');
            clearTimeout(typingTimer);

            if (proxyConnection.state === signalR.HubConnectionState.Connected) {
                proxyConnection.invoke("StartTyping", userName, currentGroupName).catch(err => console.error(err));
            }

            typingTimer = setTimeout(() => {
                if (proxyConnection.state === signalR.HubConnectionState.Connected) {
                    proxyConnection.invoke("StopTyping", userName, currentGroupName).catch(err => console.error(err));
                }
            }, doneTypingInterval);
        }
    });

    // Handle UserTyping event
    proxyConnection.on("UserTyping", (user, group) => {
        if (group) {
            let gTyping = document.getElementById(`typing-${group}`);
            if (!gTyping) {
                const gUL = document.getElementById(`ul-${group}`);
                if (gUL) {
                    gTyping = document.createElement('div');
                    gTyping.id = `typing-${group}`;
                    gTyping.style.fontSize = "0.7em";
                    gTyping.style.color = "#888";
                    gUL.parentNode.insertBefore(gTyping, gUL.nextSibling);
                }
            }
            if (gTyping) gTyping.textContent = `${user} is typing...`;
        } else {
            let typingDiv = document.getElementById("typing-indicator");
            if (!typingDiv) {
                typingDiv = document.createElement('div');
                typingDiv.id = "typing-indicator";
                typingDiv.style.fontSize = "0.8em";
                typingDiv.style.color = "#888";
                conversationUL.parentNode.insertBefore(typingDiv, conversationUL.nextSibling);
            }
            typingDiv.textContent = `${user} is typing...`;
        }
    });

    // Handle StopTyping event
    proxyConnection.on("UserStoppedTyping", (user, group) => {
        const id = group ? `typing-${group}` : "typing-indicator";
        const div = document.getElementById(id);
        if (div) div.textContent = "";
    });

    // Create message element
    function appendMessage(list, sender, text, isMe = false, isSystem = false, serverTime = null) {
        if (!list) return;
        const li = document.createElement('li');
        li.className = isSystem ? 'system-msg' : (isMe ? 'me' : 'other');
        const displayTime = serverTime || new Date().toLocaleTimeString();

        li.innerHTML = `
            <div class="meta"><strong>${sender}</strong> • <small>${displayTime}</small></div>
            <div class="body">${text}</div>`;

        list.appendChild(li);
        list.scrollTop = list.scrollHeight;
    }

    // Start Hub connection
    proxyConnection.start()
        .then(async () => {
            console.log("Connected to Hub!");
            connStatus.textContent = "Online";
            connStatus.className = "status-online";

            // Register user
            const data = await proxyConnection.invoke("Register", userName);
            console.log("Registration Data:", data);

            // Load public history
            if (data && data.messageHistory) {
                conversationUL.innerHTML = '';
                data.messageHistory.forEach(msg => {
                    appendMessage(conversationUL, msg.userName, msg.body, msg.userName === userName, false, msg.sentAt);
                });
                appendMessage(conversationUL, "System", "Chat history loaded.", false, true);
            }

            // Load joined groups
            if (data && data.userGroups) {
                renderUserGroups(data.userGroups);
            }
        })
        .catch(err => {
            console.error("Connection Error:", err);
            connStatus.textContent = "Offline";
            connStatus.className = "status-offline";
        });

    // Send public message
    sendBtn.addEventListener('click', async () => {
        const msg = messageInput.value.trim();
        if (!msg) return;
        try {
            await proxyConnection.invoke("Send", userName, msg);
            appendMessage(conversationUL, `${userName} (you)`, msg, true);
            messageInput.value = '';
        } catch (err) { console.error("Send failed:", err); }
    });

    // Join new group
    joinGroupBtn.addEventListener('click', async () => {
        const groupName = groupNameInput.value.trim();
        if (!groupName) return;

        try {
            const history = await proxyConnection.invoke("JoinGroup", groupName, userName);

            // Create group UI
            if (!document.getElementById(`group-box-${groupName}`)) {
                const emptyMsg = joinedGroupsContainer.querySelector('.empty-msg');
                if (emptyMsg) emptyMsg.remove();

                const groupHtml = `
                    <div id="group-box-${groupName}" class="group-item-box" style="margin-bottom:20px; border:1px solid #eee; padding:15px; border-radius:8px;">
                        <h4 style="color:#2c3e50; margin-top:0;">Group: ${groupName}</h4>
                        <ul id="ul-${groupName}" class="messages-list" style="height:200px; overflow-y:auto; background:#f9f9f9; border:1px solid #eee; padding:10px; list-style:none; display:flex; flex-direction:column; gap:8px;"></ul>
                        <div class="input-group" style="margin-top:10px;">
                            <input type="text" id="input-${groupName}" placeholder="Message to group..." style="flex:1; padding:8px;" />
                            <button onclick="sendToGroup('${groupName}')" style="padding:8px 15px;">Send</button>
                        </div>
                    </div>`;
                joinedGroupsContainer.insertAdjacentHTML('beforeend', groupHtml);
            }

            // Show group history
            const gUL = document.getElementById(`ul-${groupName}`);
            gUL.innerHTML = '';
            if (history) {
                history.forEach(msg => {
                    appendMessage(gUL, msg.userName, msg.body, msg.userName === userName, false, msg.sentAt);
                });
            }
            groupNameInput.value = '';
        } catch (err) { console.error("Join Group Error:", err); }
    });

    // Send group message
    window.sendToGroup = async function (groupName) {
        const inp = document.getElementById(`input-${groupName}`);
        const msg = inp.value.trim();
        if (!msg) return;
        try {
            await proxyConnection.invoke("SendToGroup", groupName, userName, msg);
            appendMessage(document.getElementById(`ul-${groupName}`), `${userName} (you)`, msg, true);
            inp.value = '';
        } catch (err) { console.error("Send to group failed:", err); }
    };

    // Receive public message
    proxyConnection.on("ReciveMessage", (sender, message, serverTime) => {
        appendMessage(conversationUL, sender, message, sender === userName, false, serverTime);
    });

    // Receive group message
    proxyConnection.on("ReciveMessageFromGroup", (sender, message, serverTime, groupName) => {
        const gUL = document.getElementById(`ul-${groupName}`);
        if (gUL) appendMessage(gUL, sender, message, sender === userName, false, serverTime);
    });

    // Update online list
    proxyConnection.on("OnlineUsers", users => updateOnlineUsersUI(users));

    // Handle user leave
    proxyConnection.on("UserDisconnected", user => {
        appendMessage(conversationUL, "System", `${user} left the chat`, false, true);
    });

    // Receive private message
    proxyConnection.on("ReceivePrivateMessage", (sender, message, time) => {
        if (sender === userName) return; // Ignore self
        const list = document.getElementById("privateMessagesList");

        if (window.selectedUser !== sender) {
            window.selectedUser = sender;
            document.getElementById("privateChatName").textContent = sender;
            const pTab = document.getElementById('privateTabBtn');
            pTab.style.display = 'block';
            pTab.textContent = "New Msg: " + sender;
        }
        appendMessage(list, sender, message, false, false, time);
    });

    // Close private window
    window.closePrivateChat = function () {
        document.getElementById('privateTabBtn').style.display = 'none';
        openTab(null, 'onlineSection');
    };

    // Update online UI
    function updateOnlineUsersUI(list) {
        if (!onlineUsersListUI) return;
        onlineUsersListUI.innerHTML = '';

        list.forEach(u => {
            if (u === userName) return;
            const li = document.createElement('li');
            li.className = "group-link-btn";
            li.textContent = "💬 Chat with " + u;
            li.style.cursor = "pointer";

            // Click user chat
            li.onclick = async (e) => {
                window.selectedUser = u;
                document.getElementById("privateChatName").textContent = u;
                const list = document.getElementById("privateMessagesList");
                list.innerHTML = '';

                // Fetch private history
                try {
                    const history = await proxyConnection.invoke("GetPrivateHistory", u);
                    if (history && history.length > 0) {
                        history.forEach(msg => {
                            appendMessage(list, msg.userName, msg.body, msg.userName === userName, false, msg.sentAt);
                        });
                    }
                } catch (err) {
                    console.error("Error loading private history:", err);
                }

                // Show private tab
                const pTab = document.getElementById('privateTabBtn');
                pTab.style.display = 'block';
                pTab.textContent = "Chat: " + u;
                pTab.click();
            };
            onlineUsersListUI.appendChild(li);
        });
    }

    // Send private message
    const sendPrivateBtn = document.getElementById("sendPrivateBtn");
    sendPrivateBtn.addEventListener('click', async () => {
        const msg = document.getElementById("privateMessageInp").value.trim();
        if (!msg || !window.selectedUser) return;

        try {
            await proxyConnection.invoke("SendPrivateMessage", window.selectedUser, msg);
            const list = document.getElementById("privateMessagesList");
            appendMessage(list, userName, msg, true, false);
            document.getElementById("privateMessageInp").value = '';
        } catch (err) {
            console.error("Private send failed:", err);
        }
    });

    // Render group list
    function renderUserGroups(groups) {
        const container = document.getElementById("joinedGroupsContainer");
        if (!groups || groups.length === 0) return;

        container.innerHTML = '<h4 style="color:#2c3e50;">My Groups:</h4>';
        const list = document.createElement('ul');
        list.className = "user-groups-list";
        list.style.listStyle = "none";
        list.style.padding = "0";

        groups.forEach(groupName => {
            const li = document.createElement('li');
            li.innerHTML = `<button class="group-link-btn" onclick="loadGroupChat('${groupName}')">${groupName}</button>`;
            list.appendChild(li);
        });
        container.appendChild(list);
    }

    // Load group history
    window.loadGroupChat = async function (groupName) {
        console.log("Loading history for group:", groupName);
        try {
            const history = await proxyConnection.invoke("JoinGroup", groupName, userName);
            createGroupBoxUI(groupName);

            const gUL = document.getElementById(`ul-${groupName}`);
            gUL.innerHTML = '';

            if (history && history.length > 0) {
                history.forEach(msg => {
                    appendMessage(gUL, msg.userName, msg.body, msg.userName === userName, false, msg.sentAt);
                });
            } else {
                appendMessage(gUL, "System", "No previous messages in this group.", false, true);
            }
        } catch (err) {
            console.error("Error loading group:", err);
        }
    };

    // Create group box
    function createGroupBoxUI(groupName) {
        if (document.getElementById(`group-box-${groupName}`)) return;

        const container = document.getElementById("joinedGroupsContainer");
        const groupHtml = `
        <div id="group-box-${groupName}" class="group-item-box active-group">
            <div style="display:flex; justify-content:space-between; align-items:center;">
                <h4 style="margin:0;">Group: ${groupName}</h4>
                <button onclick="this.parentElement.parentElement.remove()" style="background:red; padding:2px 8px;">X</button>
            </div>
            <ul id="ul-${groupName}" class="messages-list" style="height:250px;"></ul>
            <div class="input-group">
                <input type="text" id="input-${groupName}" placeholder="Message to ${groupName}..." />
                <button onclick="sendToGroup('${groupName}')">Send</button>
            </div>
        </div>`;
        container.insertAdjacentHTML('afterbegin', groupHtml);
    }

    // Call private hub
    window.sendPrivate = async function (receiverName, messageBody) {
        if (!receiverName || !messageBody) return;
        try {
            await proxyConnection.invoke("SendPrivateMessage", receiverName, messageBody);
            console.log("Sent successfully to: " + receiverName);
        } catch (err) {
            console.error("Hub Error: ", err);
        }
    };
});