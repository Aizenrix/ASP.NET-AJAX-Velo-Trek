const el = id => document.getElementById(id);
const value = id => el(id).value.trim();
let room = null;
let stream = null;
let typingAt = -Infinity;
let typingTimeout;

function feed(text, kind = '') {
  const item = document.createElement('li');
  item.textContent = text;
  item.className = kind;
  el('feed').prepend(item);
  if (el('feed').children.length > 100) el('feed').lastElementChild.remove();
}

function setRoom(next) {
  room = next;
  el('current').textContent = next || '—';
  el('typing').textContent = '';
}

function handleError(error) {
  feed(error.message || String(error), 'system');
}

function action(id, handler, event = 'click') {
  el(id).addEventListener(event, async e => {
    e.preventDefault();
    try { await handler(); } catch (error) { handleError(error); }
  });
}

function requireRoom() {
  if (!room) throw new Error('Сначала войдите в комнату.');
  return room;
}

async function post(path, body) {
  const options = { method: 'POST' };
  if (body) {
    options.headers = { 'Content-Type': 'application/json' };
    options.body = JSON.stringify(body);
  }
  const response = await fetch(path, options);
  if (!response.ok) throw new Error('Ошибка HTTP ' + response.status);
}

function showConnection(status, connected) {
  el('status').textContent = status;
  el('actions').disabled = !connected;
  el('start').disabled = !connected || stream !== null;
}

function stopStream() {
  stream?.dispose();
  stream = null;
  el('stop').disabled = true;
  el('start').disabled = connection.state !== signalR.HubConnectionState.Connected;
}

const connection = new signalR.HubConnectionBuilder()
  .withUrl('/monitor')
  .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
  .build();

connection.on('Connected', id => feed('Подключился ' + id));
connection.on('Disconnected', id => feed('Отключился ' + id));
connection.on('Broadcast', (id, text) => feed(id + ' · ' + text));
connection.on('Joined', name => { setRoom(name); feed('Вы вошли в ' + name, 'room'); });
connection.on('Left', name => { setRoom(null); feed('Вы вышли из ' + name, 'room'); });
connection.on('RoomMessage', (name, id, text) => feed('[' + name + '] ' + id + ' · ' + text, 'room'));
connection.on('PrivateMessage', (id, text) => feed('Приватное от ' + id + ' · ' + text, 'private'));
connection.on('PrivateSent', id => feed('Приватное отправлено ' + id, 'private'));
connection.on('SystemMessage', text => feed('Система · ' + text, 'system'));
connection.on('Typing', () => {
  el('typing').textContent = 'Пользователь печатает…';
  clearTimeout(typingTimeout);
  typingTimeout = setTimeout(() => { el('typing').textContent = ''; }, 2000);
});

connection.on('PresenceChanged', (count, users) => {
  el('online').textContent = count;
  el('users').replaceChildren(...users.map(user => {
    const item = document.createElement('li');
    const button = document.createElement('button');
    button.type = 'button';
    button.textContent = user.id;
    button.addEventListener('click', () => { el('target').value = user.id; });
    item.append(button, ' · ' + (user.room || 'без комнаты'));
    return item;
  }));
});

connection.onreconnecting(() => {
  stopStream();
  showConnection('Переподключение…', false);
  el('identity').textContent = '—';
  el('online').textContent = '—';
  el('users').replaceChildren();
});
connection.onreconnected(async id => {
  el('identity').textContent = id;
  try {
    if (room) await connection.invoke('JoinRoom', room);
  } catch (error) {
    setRoom(null);
    handleError(error);
  }
  if (connection.state === signalR.HubConnectionState.Connected) {
    showConnection('Подключено', true);
  }
});
connection.onclose(() => showConnection('Соединение потеряно', false));

action('broadcast', async () => {
  await connection.invoke('Broadcast', value('public-text'));
  el('public-text').value = '';
}, 'submit');
action('join', () => connection.invoke('JoinRoom', value('room')), 'submit');
action('leave', () => connection.invoke('LeaveRoom', requireRoom()));
action('room-message', async () => {
  await connection.invoke('SendRoom', requireRoom(), value('room-text'));
  el('room-text').value = '';
}, 'submit');
action('private', async () => {
  await connection.invoke('SendPrivate', value('target'), value('private-text'));
  el('private-text').value = '';
}, 'submit');
action('system', () => post('/api/system'));
action('external', () => post('/api/room', {
  target: value('room') || requireRoom(), text: value('room-text')
}));

el('room-text').addEventListener('input', () => {
  const now = performance.now();
  if (!room || now - typingAt < 500) return;
  typingAt = now;
  connection.invoke('Typing', room).catch(handleError);
});

action('stream', () => {
  if (stream) return;
  el('numbers').replaceChildren();
  stream = connection.stream('StreamNumbers', el('maximum').valueAsNumber).subscribe({
    next(number) {
      const item = document.createElement('span');
      item.textContent = number;
      el('numbers').append(item);
      if (el('numbers').children.length > 40) el('numbers').firstElementChild.remove();
    },
    complete: stopStream,
    error(error) { handleError(error); stopStream(); }
  });
  el('start').disabled = true;
  el('stop').disabled = false;
}, 'submit');
action('stop', stopStream);

connection.start().then(() => {
  el('identity').textContent = connection.connectionId;
  showConnection('Подключено', true);
}).catch(error => {
  showConnection('Соединение потеряно', false);
  handleError(error);
});
