// SignalR Chat Connection - Single connection for entire app
let chatConnection;
let selectedChatUser = null;
let allUsersCache = [];

// =====================================================
// SOUND SYSTEM - Pleasant two-tone beep
// =====================================================
var chatSoundManager = (function () {
    var soundEnabled = true;

    function playTwoToneBeep() {
        if (!soundEnabled) return;
        try {
            var audioCtx = new (window.AudioContext || window.webkitAudioContext)();
            // First tone - higher
            var osc1 = audioCtx.createOscillator();
            var gain1 = audioCtx.createGain();
            osc1.connect(gain1);
            gain1.connect(audioCtx.destination);
            osc1.frequency.value = 880;
            osc1.type = 'sine';
            gain1.gain.setValueAtTime(0.15, audioCtx.currentTime);
            gain1.gain.exponentialRampToValueAtTime(0.001, audioCtx.currentTime + 0.2);
            osc1.start(audioCtx.currentTime);
            osc1.stop(audioCtx.currentTime + 0.2);
            // Second tone - lower
            var osc2 = audioCtx.createOscillator();
            var gain2 = audioCtx.createGain();
            osc2.connect(gain2);
            gain2.connect(audioCtx.destination);
            osc2.frequency.value = 660;
            osc2.type = 'sine';
            gain2.gain.setValueAtTime(0.001, audioCtx.currentTime + 0.12);
            gain2.gain.linearRampToValueAtTime(0.15, audioCtx.currentTime + 0.15);
            gain2.gain.exponentialRampToValueAtTime(0.001, audioCtx.currentTime + 0.35);
            osc2.start(audioCtx.currentTime + 0.12);
            osc2.stop(audioCtx.currentTime + 0.35);
        } catch (e) { }
    }

    function toggleSound() {
        soundEnabled = !soundEnabled;
        return soundEnabled;
    }

    function isSoundEnabled() {
        return soundEnabled;
    }

    function setSoundEnabled(val) {
        soundEnabled = val;
    }

    return {
        playTwoToneBeep: playTwoToneBeep,
        toggleSound: toggleSound,
        isSoundEnabled: isSoundEnabled,
        setSoundEnabled: setSoundEnabled
    };
})();

// =====================================================
// CHAT NOTIFICATION SYSTEM (cross-page)
// =====================================================
var chatNotification = (function () {
    var unreadCount = 0;
    var lastCheckedUnread = 0;
    var pollInterval = null;
    var isChatPageOpen = false;
    var _originalTitle = '';

    function init() {
        _originalTitle = document.title.replace(/^\(\d+\)\s*/, '');
        checkChatPage();
        pollUnreadCount();
        pollInterval = setInterval(function () {
            pollUnreadCount();
        }, 5000);
        // Re-check chat page on visibility change
        document.addEventListener('visibilitychange', function () {
            if (!document.hidden) {
                checkChatPage();
                pollUnreadCount();
            }
        });
    }

    function checkChatPage() {
        if (window.location.pathname.toLowerCase().indexOf('/chat/chat') !== -1) {
            if (!isChatPageOpen) {
                isChatPageOpen = true;
                markAsRead();
            }
        } else {
            isChatPageOpen = false;
        }
    }

    function pollUnreadCount() {
        fetch(getBaseUrl() + '/Chat/GetUnreadCount')
            .then(function (res) { return res.json(); })
            .then(function (data) {
                if (data && data.count !== undefined) {
                    var newCount = data.count;
                    if (newCount > lastCheckedUnread && !isChatPageOpen && lastCheckedUnread !== 0) {
                        var diff = newCount - lastCheckedUnread;
                        showNewMessageToast(diff);
                        chatSoundManager.playTwoToneBeep();
                    } else if (newCount > 0 && lastCheckedUnread === 0 && !isChatPageOpen) {
                        showNewMessageToast(newCount);
                        chatSoundManager.playTwoToneBeep();
                    }
                    lastCheckedUnread = newCount;
                    unreadCount = newCount;
                    updateBadge();
                }
            })
            .catch(function () { });
    }

    function updateBadge() {
        // Navbar sidebar badge
        var badge = document.getElementById('chat-unread-badge');
        if (badge) {
            if (unreadCount > 0) {
                badge.textContent = unreadCount > 99 ? '99+' : unreadCount;
                badge.style.display = 'inline-flex';
            } else {
                badge.style.display = 'none';
            }
        }
        // Widget badge
        var widgetBadge = document.getElementById('chatBadge');
        if (widgetBadge) {
            if (unreadCount > 0 && typeof chatState !== 'undefined' && chatState !== 'open') {
                widgetBadge.textContent = unreadCount > 99 ? '99+' : unreadCount;
                widgetBadge.style.display = 'block';
            } else {
                widgetBadge.style.display = 'none';
            }
        }
        // Page title
        if (unreadCount > 0 && !isChatPageOpen) {
            document.title = '(' + unreadCount + ') ' + _originalTitle;
        } else {
            document.title = _originalTitle;
        }
    }

    function setUnreadCount(count) {
        unreadCount = count;
        lastCheckedUnread = count;
        updateBadge();
    }

    function showNewMessageToast(newMessages) {
        var container = document.getElementById('chat-toast-container');
        if (!container) return;

        // Remove existing toasts
        var existingToasts = container.querySelectorAll('.chat-toast');
        existingToasts.forEach(function (t) {
            if (t.parentNode) t.parentNode.removeChild(t);
        });

        var toast = document.createElement('div');
        toast.className = 'chat-toast notification-enter';
        toast.innerHTML =
            '<div class="chat-toast-icon"><i class="fas fa-comment-dots"></i></div>' +
            '<div class="chat-toast-content">' +
            '<div class="chat-toast-title">New Message' + (newMessages > 1 ? 's' : '') + '</div>' +
            '<div class="chat-toast-body">You have ' + newMessages + ' unread message' + (newMessages > 1 ? 's' : '') + '</div>' +
            '</div>' +
            '<a href="' + getBaseUrl() + '/Chat/Chat" class="chat-toast-action">Open Chat</a>' +
            '<button class="chat-toast-close" onclick="chatNotification.dismissToast(this)">&times;</button>';

        container.appendChild(toast);

        setTimeout(function () {
            if (toast.parentNode) {
                toast.className = 'chat-toast notification-exit';
                setTimeout(function () {
                    if (toast.parentNode) toast.parentNode.removeChild(toast);
                }, 400);
            }
        }, 5000);
    }

    function dismissToast(btn) {
        var toast = btn.closest('.chat-toast');
        if (toast) {
            toast.className = 'chat-toast notification-exit';
            setTimeout(function () {
                if (toast.parentNode) toast.parentNode.removeChild(toast);
            }, 400);
        }
    }

    function markAsRead() {
        fetch(getBaseUrl() + '/Chat/MarkAsRead', { method: 'POST' })
            .then(function () {
                unreadCount = 0;
                lastCheckedUnread = 0;
                updateBadge();
            })
            .catch(function () { });
    }

    function resetUnread() {
        unreadCount = 0;
        lastCheckedUnread = 0;
        updateBadge();
    }

    return {
        init: init,
        pollUnreadCount: pollUnreadCount,
        dismissToast: dismissToast,
        markAsRead: markAsRead,
        resetUnread: resetUnread,
        setUnreadCount: setUnreadCount,
        updateBadge: updateBadge,
        isChatPageOpen: function () { return isChatPageOpen; }
    };
})();

// =====================================================
// HELPER FUNCTIONS
// =====================================================
function getUserId() {
    var meta = document.querySelector('meta[name="user-id"]');
    if (!meta) return 0;
    var val = parseInt(meta.content);
    return isNaN(val) ? 0 : val;
}

function getBaseUrl() {
    return (window.baseUrl || '');
}

function escHtml(str) {
    if (!str) return '';
    var div = document.createElement('div');
    div.textContent = str;
    return div.innerHTML;
}

function confirmDelete(msg) { return confirm(msg || 'Are you sure you want to delete this?'); }

function formatDate(dateStr) {
    if (!dateStr) return '';
    var d = new Date(dateStr);
    return d.toLocaleDateString('en-GB', { day: '2-digit', month: 'short', year: 'numeric' });
}

// Robust helper: wait for connection with timeout, returns Promise
function ensureConnection(timeoutMs) {
    timeoutMs = timeoutMs || 15000;
    return new Promise(function (resolve, reject) {
        if (chatConnection && chatConnection.state === 'Connected') {
            resolve();
            return;
        }
        var elapsed = 0;
        var interval = 300;
        var timer = setInterval(function () {
            elapsed += interval;
            if (chatConnection && chatConnection.state === 'Connected') {
                clearInterval(timer);
                resolve();
            } else if (elapsed >= timeoutMs) {
                clearInterval(timer);
                if (chatConnection && (chatConnection.state === 'Disconnected' || chatConnection.state === 'Disconnecting')) {
                    console.log('[Chat] Connection lost, attempting reconnect...');
                    chatConnection.start().then(function () {
                        resolve();
                    }).catch(function (err) {
                        reject(new Error('Cannot connect to chat server. Please refresh the page.'));
                    });
                } else {
                    reject(new Error('Chat connection timeout. Please refresh.'));
                }
            }
        }, interval);
    });
}

// =====================================================
// SIGNALR CONNECTION (for widget on all pages)
// =====================================================
async function startChat() {
    var userId = getUserId();
    if (!userId || userId <= 0) {
        console.log('[Chat] No valid userId, skipping chat connection.');
        return;
    }

    if (chatConnection) {
        try { await chatConnection.stop(); } catch (e) { }
    }

    chatConnection = new signalR.HubConnectionBuilder()
        .withUrl(getBaseUrl() + "/chathub", {
            transport: signalR.HttpTransportType.WebSockets | signalR.HttpTransportType.LongPolling,
            skipNegotiation: false
        })
        .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
        .configureLogging(signalR.LogLevel.Warning)
        .build();

    chatConnection.on("ReceiveMessage", function (message) {
        appendChatMessage(message);
        if (typeof chatState !== 'undefined' && chatState !== 'open') {
            if (typeof incrementUnread === 'function') incrementUnread();
        }
        // Play sound and update badge on non-chat pages
        if (!chatNotification.isChatPageOpen()) {
            chatSoundManager.playTwoToneBeep();
            chatNotification.pollUnreadCount();
        }
    });

    chatConnection.on("ReceivePrivateMessage", function (message) {
        appendChatMessage(message);
        if (typeof chatState !== 'undefined' && chatState !== 'open') {
            if (typeof incrementUnread === 'function') incrementUnread();
        }
        if (!chatNotification.isChatPageOpen()) {
            chatSoundManager.playTwoToneBeep();
            chatNotification.pollUnreadCount();
        }
    });

    chatConnection.on("OnlineUsersUpdated", function (onlineUserIds) {
        onlineUserIds = onlineUserIds || [];
        updateOnlineUsers(onlineUserIds);
    });

    chatConnection.on("UnreadCountUpdated", function (count) {
        // count can be a number (for private) or dictionary (for public broadcast)
        if (typeof count === 'number') {
            chatNotification.setUnreadCount(count);
        } else if (typeof count === 'object' && count !== null) {
            var uid = getUserId();
            if (uid && count[uid] !== undefined) {
                chatNotification.setUnreadCount(count[uid]);
            }
        }
    });

    // Task notification handler (from ChatHub.NotifyTaskAssigned / NotifyTaskUpdated)
    chatConnection.on("ReceiveTaskNotification", function (notif) {
        if (!notif) return;
        var taskUrl = getBaseUrl() + '/Task';
        var title = 'FrontOffice ERP';
        var body = notif.message || 'You have a new task notification.';
        var icon = getBaseUrl() + '/icons/icon-192x192.png';
        // Play notification sound (defined in _Layout.cshtml)
        if (typeof playNotifSound === 'function') playNotifSound();
        // Show browser notification + in-app toast (defined in _Layout.cshtml)
        if (typeof showBrowserNotification === 'function') showBrowserNotification(title, body, icon, taskUrl);
    });

    chatConnection.onreconnecting(function (error) {
        console.log('[Chat] Reconnecting...', error);
        var connDot = document.getElementById('onlineUsersCount');
        if (connDot) connDot.textContent = '...';
    });

    chatConnection.onreconnected(function (connectionId) {
        console.log('[Chat] Reconnected:', connectionId);
        var userId = getUserId();
        if (userId > 0) {
            chatConnection.invoke("JoinChat", userId).catch(function (err) {
                console.error('[Chat] Re-join error:', err);
            });
        }
    });

    chatConnection.onclose(function (error) {
        console.log('[Chat] Connection closed:', error);
        setTimeout(startChat, 5000);
    });

    try {
        await chatConnection.start();
        console.log('[Chat] Connected successfully. UserId:', userId);
        if (userId > 0) {
            await chatConnection.invoke("JoinChat", userId);
        }
        loadOnlineUsers();
    } catch (err) {
        console.error("[Chat] Connection error:", err);
        setTimeout(startChat, 5000);
    }
}

// =====================================================
// WIDGET: Send message
// =====================================================
async function sendChatMessage() {
    var input = document.getElementById('chatInput');
    if (!input) return;
    var userId = getUserId();
    var message = input.value.trim();
    if (!message || !userId || userId <= 0) return;

    var receiverId = selectedChatUser ? selectedChatUser.id : null;

    try {
        var res = await fetch(getBaseUrl() + '/Chat/SendMessageApi', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                senderId: userId,
                receiverId: receiverId,
                message: message,
                messageType: 'Text'
            })
        });
        var data = await res.json();
        if (data.success) {
            if (data.message) appendChatMessage(data.message);
            input.value = '';
            input.focus();
        } else {
            alert("Failed to send: " + (data.error || 'Unknown error.'));
        }
    } catch (err) {
        console.error("[Chat] Send error:", err);
        alert("Network error: " + err.message);
    }
}

function selectChatUser(id, fullName) {
    selectedChatUser = { id: id, name: '', fullName: fullName };
    updateChatHeader();
    updateOnlineUsersUI();
    clearChatMessages();
    loadPrivateChat(id);
}

function clearChatSelection() {
    selectedChatUser = null;
    updateChatHeader();
    updateOnlineUsersUI();
    clearChatMessages();
    loadChatHistory();
}

function updateChatHeader() {
    var header = document.getElementById('chatPrivateTarget');
    if (!header) return;
    if (selectedChatUser) {
        header.style.display = 'block';
        header.innerHTML = '<div class="d-flex align-items-center justify-content-between px-2 py-1 bg-info text-white small">' +
            '<span><i class="fas fa-lock me-1"></i>Private: <strong>' + escHtml(selectedChatUser.fullName) + '</strong></span>' +
            '<button class="btn btn-sm btn-light border-0 p-0 px-1" onclick="clearChatSelection()" title="Back to Room"><i class="fas fa-times"></i></button>' +
            '</div>';
    } else {
        header.style.display = 'none';
        header.innerHTML = '';
    }
}

function clearChatMessages() {
    var container = document.getElementById('chatMessages');
    if (container) container.innerHTML = '';
}

function appendChatMessage(msg) {
    var container = document.getElementById('chatMessages');
    if (!container) return;
    var userId = getUserId();
    if (selectedChatUser) {
        var isBetweenUs = (msg.senderId === userId && msg.receiverId === selectedChatUser.id) ||
            (msg.senderId === selectedChatUser.id && msg.receiverId === userId);
        if (!isBetweenUs) return;
    } else {
        if (msg.receiverId && msg.receiverId !== null && msg.receiverId !== userId && msg.senderId !== userId) return;
    }
    var isSent = msg.senderId === userId;
    var div = document.createElement('div');
    div.className = 'd-flex mb-2 ' + (isSent ? 'justify-content-end' : 'justify-content-start');
    var senderName = isSent ? 'You' : (msg.sender ? (msg.sender.fullName || msg.sender.username || 'Unknown') : 'Unknown');
    var time = new Date(msg.sentAt).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
    var content = '';
    if (msg.messageType === 'File') {
        content = '<div class="card shadow-sm" style="max-width:280px;"><div class="card-body p-2"><i class="fas fa-file me-1 text-primary"></i><a href="' +
            getBaseUrl() + msg.filePath + '" target="_blank">' + (msg.fileName || 'File') + '</a></div>' +
            '<div class="card-footer p-1 text-muted small">' + time + '</div></div>';
    } else {
        content = '<div class="card shadow-sm ' + (isSent ? 'bg-primary text-white' : 'bg-light') + '" style="max-width:280px;">' +
            '<div class="card-body p-2" style="font-size:0.85rem;">' + escHtml(msg.message) + '</div>' +
            '<div class="card-footer p-1 ' + (isSent ? 'bg-transparent text-white-50' : 'text-muted') + ' small">' +
            senderName + ' - ' + time + '</div></div>';
    }
    div.innerHTML = content;
    container.appendChild(div);
    if (typeof chatState !== 'undefined' && chatState === 'open') {
        container.scrollTop = container.scrollHeight;
    }
}

async function loadChatHistory() {
    try {
        var response = await fetch(getBaseUrl() + '/Chat/GetRecentMessages');
        if (!response.ok) return;
        var messages = await response.json();
        clearChatMessages();
        messages.forEach(function (msg) { appendChatMessage(msg); });
    } catch (err) { console.error("[Chat] Load history error:", err); }
}

async function loadPrivateChat(otherUserId) {
    var userId = getUserId();
    try {
        var response = await fetch(getBaseUrl() + '/Chat/GetPrivateMessages?user1Id=' + userId + '&user2Id=' + otherUserId);
        if (!response.ok) return;
        var messages = await response.json();
        clearChatMessages();
        messages.forEach(function (msg) { appendChatMessage(msg); });
    } catch (err) { console.error("[Chat] Load private chat error:", err); }
}

async function uploadChatFile(input) {
    var userId = getUserId();
    if (!input.files.length || !userId || userId <= 0) return;
    var formData = new FormData();
    formData.append('file', input.files[0]);
    formData.append('senderId', userId);
    var receiverId = selectedChatUser ? selectedChatUser.id : null;
    try {
        var response = await fetch(getBaseUrl() + '/Chat/UploadFile', { method: 'POST', body: formData });
        var result = await response.json();
        if (result.success) {
            // Send file message via HTTP POST (reliable, no SignalR dependency)
            var r2 = await fetch(getBaseUrl() + '/Chat/SendMessageApi', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    senderId: userId,
                    receiverId: receiverId,
                    message: result.filePath,
                    messageType: 'File',
                    fileName: result.fileName
                })
            });
            var data2 = await r2.json();
            if (data2.success && data2.message) {
                appendChatMessage(data2.message);
            } else {
                console.error('[Chat] File send failed:', data2.error);
            }
        }
    } catch (err) { console.error("[Chat] Upload error:", err); }
    input.value = '';
}

// =====================================================
// ONLINE USERS
// =====================================================
var onlineUserIds = [];

async function loadOnlineUsers() {
    var userId = getUserId();
    try {
        var response = await fetch(getBaseUrl() + '/Chat/GetOnlineUsers');
        if (!response.ok) return;
        var users = await response.json();
        allUsersCache = users;
        var container = document.getElementById('onlineUsersList');
        var countBadge = document.getElementById('onlineUsersCount');
        if (!container) return;
        var onlineList = users.filter(function (u) {
            return onlineUserIds.indexOf(u.id) !== -1 && u.id !== userId;
        });
        if (countBadge) countBadge.textContent = onlineUserIds.length;
        updateOnlineUsersList(container, onlineList);
    } catch (err) { console.error("[Chat] Load online users error:", err); }
}

function updateOnlineUsers(userIds) {
    var userId = getUserId();
    onlineUserIds = userIds || [];
    var container = document.getElementById('onlineUsersList');
    var countBadge = document.getElementById('onlineUsersCount');
    if (!container) return;
    var onlineList = allUsersCache.filter(function (u) {
        return onlineUserIds.indexOf(u.id) !== -1 && u.id !== userId;
    });
    if (countBadge) countBadge.textContent = onlineUserIds.length;
    updateOnlineUsersList(container, onlineList);
    if (typeof loadOnlineUsersForPage === 'function') loadOnlineUsersForPage();
}

function updateOnlineUsersUI() {
    if (typeof loadOnlineUsersForPage === 'function') loadOnlineUsersForPage();
}

function updateOnlineUsersList(container, onlineList) {
    if (!container) return;
    if (onlineList.length === 0) {
        container.innerHTML = '<div class="text-muted small p-2">No other users online</div>';
    } else {
        container.innerHTML = onlineList.map(function (u) {
            var isSelected = selectedChatUser && selectedChatUser.id === u.id;
            var highlight = isSelected ? 'bg-info text-white' : '';
            var userName = escHtml(u.fullName || u.username);
            var clickAction = 'onclick="selectChatUser(' + u.id + ', \'' + (u.fullName || u.username).replace(/'/g, "\\'") + '\')"';
            return '<div class="d-flex align-items-center p-1 px-2 online-user-item ' + highlight + '" ' + clickAction +
                ' style="cursor:pointer; border-radius:4px; margin-bottom:2px;" title="Click to chat privately with ' + userName + '">' +
                '<span class="me-2"><i class="fas fa-circle text-success" style="font-size:8px;"></i></span>' +
                '<span class="small">' + userName + '</span></div>';
        }).join('');
    }
}

// =====================================================
// CHAT WIDGET STATE MACHINE (moved here so it always loads)
// =====================================================
var chatState = 'closed';
var widgetUnreadCount = 0;

function setChatState(newState) {
    chatState = newState;
    var box = document.getElementById('chatBox');
    var body = document.getElementById('chatBody');
    var icon = document.getElementById('chatMinIcon');
    var btnIcon = document.getElementById('chatBtnIcon');
    var badge = document.getElementById('chatBadge');
    var notifDot = document.getElementById('chatNotifDot');

    if (!box) return;
    box.classList.remove('chat-state-closed', 'chat-state-open', 'chat-state-minimized');
    if (body) body.classList.remove('chat-body-visible', 'chat-body-hidden');

    switch (newState) {
        case 'closed':
            box.classList.add('chat-state-closed');
            if (btnIcon) btnIcon.className = 'fas fa-comments';
            break;
        case 'open':
            box.classList.add('chat-state-open');
            if (body) body.classList.add('chat-body-visible');
            if (icon) icon.className = 'fas fa-minus';
            var btnMM = document.getElementById('btnMinMax');
            if (btnMM) btnMM.title = 'Minimize';
            if (btnIcon) btnIcon.className = 'fas fa-comments';
            widgetUnreadCount = 0;
            if (badge) badge.style.display = 'none';
            if (notifDot) notifDot.style.display = 'none';
            var msgs = document.getElementById('chatMessages');
            if (msgs) msgs.scrollTop = msgs.scrollHeight;
            break;
        case 'minimized':
            box.classList.add('chat-state-minimized');
            if (body) body.classList.add('chat-body-hidden');
            if (icon) icon.className = 'fas fa-expand';
            var btnMM2 = document.getElementById('btnMinMax');
            if (btnMM2) btnMM2.title = 'Maximize';
            break;
    }
}

function openChatWidget() {
    if (chatState === 'minimized') { setChatState('open'); return; }
    if (chatState === 'closed') {
        setChatState('open');
        loadChatHistory();
    }
}

function closeChatWidget() { setChatState('closed'); }

function toggleMinimizeChat() {
    if (chatState === 'open') setChatState('minimized');
    else if (chatState === 'minimized') setChatState('open');
}

function maximizeChatWidget() { setChatState('open'); }

function incrementUnread() {
    widgetUnreadCount++;
    var badge = document.getElementById('chatBadge');
    var notifDot = document.getElementById('chatNotifDot');
    if (chatState === 'closed' && badge) { badge.textContent = widgetUnreadCount; badge.style.display = 'block'; }
    if (chatState === 'minimized') {
        if (badge) { badge.textContent = widgetUnreadCount; badge.style.display = 'block'; }
        if (notifDot) notifDot.style.display = 'block';
    }
}

// =====================================================
// INITIALIZATION
// =====================================================
document.addEventListener('DOMContentLoaded', function () {
    var userId = getUserId();
    if (userId && userId > 0) startChat();
    chatNotification.init();
});
