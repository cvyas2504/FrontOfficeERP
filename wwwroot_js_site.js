// SignalR Chat Connection
const userId = document.querySelector('meta[name="user-id"]')?.content || 0;
let chatConnection;

async function startChat() {
    chatConnection = new signalR.HubConnectionBuilder()
        .withUrl((window.baseUrl || '') + "/chathub")
        .configureLogging(signalR.LogLevel.Information)
        .build();

    chatConnection.on("ReceiveMessage", function (message) {
        appendChatMessage(message);
        // Show notification if chat is NOT fully open
        if (typeof chatState !== 'undefined' && chatState !== 'open') {
            if (typeof incrementUnread === 'function') incrementUnread();
        }
    });

    chatConnection.on("ReceivePrivateMessage", function (message) {
        appendChatMessage(message);
        if (typeof chatState !== 'undefined' && chatState !== 'open') {
            if (typeof incrementUnread === 'function') incrementUnread();
        }
    });

    try {
        await chatConnection.start();
        if (userId) await chatConnection.invoke("JoinChat", parseInt(userId));
    } catch (err) {
        console.error("Chat connection error:", err);
        setTimeout(startChat, 5000);
    }
}

function toggleChatWidget() {
    const chatBox = document.getElementById('chatBox');
    chatBox.style.display = chatBox.style.display === 'none' ? 'flex' : 'none';
    if (chatBox.style.display === 'flex') {
        loadChatHistory();
    }
}

async function sendChatMessage() {
    const input = document.getElementById('chatInput');
    const message = input.value.trim();
    if (!message || !chatConnection || !userId) return;

    try {
        await chatConnection.invoke("SendMessage", parseInt(userId), null, message, "Text");
        input.value = '';
    } catch (err) {
        console.error("Send error:", err);
    }
}

function appendChatMessage(msg) {
    const container = document.getElementById('chatMessages');
    if (!container) return;
    const isSent = msg.senderId === parseInt(userId);
    const div = document.createElement('div');
    div.className = `chat-msg ${isSent ? 'sent' : 'received'}`;

    let content = `<div class="chat-sender">${isSent ? 'You' : (msg.sender?.fullName || msg.sender?.username || 'Unknown')}</div>`;
    if (msg.messageType === 'File') {
        content += `<div><i class="fas fa-paperclip me-1"></i><a href="${(window.baseUrl || '') + msg.filePath}" target="_blank">${msg.fileName || 'File'}</a></div>`;
    } else {
        content += `<div>${msg.message}</div>`;
    }
    content += `<div class="chat-time">${new Date(msg.sentAt).toLocaleTimeString()}</div>`;
    div.innerHTML = content;
    container.appendChild(div);
    // Only auto-scroll if chat is fully open
    if (typeof chatState !== 'undefined' && chatState === 'open') {
        container.scrollTop = container.scrollHeight;
    }
}

async function loadChatHistory() {
    try {
        const response = await fetch((window.baseUrl || '') + '/Chat/GetRecentMessages');
        const messages = await response.json();
        const container = document.getElementById('chatMessages');
        container.innerHTML = '';
        messages.forEach(msg => appendChatMessage(msg));
    } catch (err) {
        console.error("Load history error:", err);
    }
}

async function uploadChatFile(input) {
    if (!input.files.length || !chatConnection || !userId) return;
    const formData = new FormData();
    formData.append('file', input.files[0]);
    formData.append('senderId', userId);

    try {
        const response = await fetch((window.baseUrl || '') + '/Chat/UploadFile', { method: 'POST', body: formData });
        const result = await response.json();
        if (result.success) {
            await chatConnection.invoke("SendMessage", parseInt(userId), null, result.filePath, "File", result.fileName);
        }
    } catch (err) {
        console.error("Upload error:", err);
    }
    input.value = '';
}

// Auto-confirm dialogs
function confirmDelete(msg) {
    return confirm(msg || 'Are you sure you want to delete this?');
}

// Format date helper
function formatDate(dateStr) {
    if (!dateStr) return '';
    const d = new Date(dateStr);
    return d.toLocaleDateString('en-GB', { day: '2-digit', month: 'short', year: 'numeric' });
}

// Initialize chat on page load
document.addEventListener('DOMContentLoaded', function () {
    if (userId) startChat();
});
