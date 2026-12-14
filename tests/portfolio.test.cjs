// Chạy từ thư mục solution bằng node --test tests/portfolio.test.cjs
const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const read = file => fs.readFileSync(path.join(__dirname, '../MyPortfolio.Web', file), 'utf8');
const site = read('wwwroot/js/site.js');
const script = page => read('Pages/' + page + '.cshtml').match(/<script>([\s\S]*?)<\/script>/)[1];
const noop = () => {};
const song = id => ({ id, title: 'Song ' + id, audioUrl: '/track' + id + '.mp3' });

function player() {
    const events = {};
    const posts = [];
    const audio = {
        src: '', paused: true,
        getAttribute(name) { return this[name]; },
        addEventListener(name, handler) { events[name] = handler; },
        play() { this.paused = false; return Promise.resolve(); },
        pause() { this.paused = true; }
    };
    const dummy = () => ({
        close: noop, replaceChildren: noop, dataset: {}, style: { display: 'none' }, addEventListener: noop,
        classList: { replace: noop, add: noop, remove: noop }
    });
    const document = {
        body: { classList: { toggle: noop } },
        querySelector: dummy,
        getElementById: id => id === 'audio-player' ? audio : dummy(),
        addEventListener: noop
    };
    const app = vm.createContext({
        document, console, URLSearchParams, CustomEvent: class {}, dispatchEvent: noop, addEventListener: noop,
        localStorage: { getItem: () => null, setItem: noop },
        fetch: async (url, options) => {
            posts.push([url, options.method]);
            return { ok: true, json: async () => ({ success: true, newCount: 1 }) };
        }
    });
    app.window = app;
    vm.runInContext(script('Shared/_Layout'), app);
    return { app, posts, audio, events };
}

test('Chỉ đếm sau khi phát, không đếm lại khi tiếp tục hoặc tua', async () => {
    const { app, posts, events } = player();
    app.playMusic(song(7), [song(7)]);
    assert.deepEqual(posts, []);
    await events.playing();
    app.togglePlay();
    app.togglePlay();
    await events.playing();
    await events.playing();
    assert.deepEqual(posts, [['/?handler=CountPlay&id=7', 'POST']]);
    assert.doesNotMatch(script('Index'), /handler=CountPlay/);
});

test('Trang chi tiết giữ ID, lần tự phát bị chặn chưa tạo lượt nghe', async () => {
    const { app, audio, posts, events } = player();
    const detail = script('Portfolio/Details');
    const play = detail.match(/function playCurrentSong\(\) \{[\s\S]*?\n        \}/)[0];
    app.songData = song(42);
    app.showToast = noop;
    const originalPlay = audio.play;
    audio.play = async () => { throw new Error('autoplay blocked'); };
    vm.runInContext(play + '\nplayCurrentSong();', app);
    await Promise.resolve();
    assert.equal(posts.length, 0);
    audio.play = originalPlay;
    app.playCurrentSong();
    await events.playing();
    assert.deepEqual(posts, [['/?handler=CountPlay&id=42', 'POST']]);
});

test('Hai mục cùng URL vẫn tăng đúng ID khi chuyển bài', async () => {
    const { app, posts, events } = player();
    const tracks = [song(1), { ...song(1), id: 2 }];
    app.playMusic(tracks[0], tracks);
    await events.playing();
    app.nextSong();
    await events.playing();
    assert.deepEqual(posts.map(([url]) => url), ['/?handler=CountPlay&id=1', '/?handler=CountPlay&id=2']);
});

function setupList(app, owner, order = [1, 2, 3]) {
    const list = {
        children: order.map(id => ({ dataset: { id: String(id) } })),
        appendChild(card) {
            this.children.splice(this.children.indexOf(card), 1);
            this.children.push(card);
        }
    };
    const songs = order.map(song);
    let drop;
    app.location = { search: '' };
    app.Sortable = { create(_, options) { drop = options.onEnd; return { option: noop }; } };
    vm.runInContext(site, app);
    app.setupSongList(list, songs, owner, 'home');
    return { songs, drag: () => {
        list.appendChild(list.children[0]);
        return drop({ oldIndex: 0, newIndex: 2 });
    } };
}

test('Khách kéo thả, giữ bài đang phát và khôi phục sau khi tải lại', async () => {
    const { app } = player();
    const storage = new Map();
    app.localStorage = { getItem: key => storage.get(key), setItem: (key, value) => storage.set(key, value) };
    const list = setupList(app, false);
    app.playMusic(list.songs[0], list.songs);
    await list.drag();
    assert.equal(app.playlist[app.currentIndex].id, 1);
    app.nextSong();
    assert.equal(app.playlist[app.currentIndex].id, 2);
    const reloaded = setupList(app, false, [4, 1, 2, 3]);
    assert.deepEqual(reloaded.songs.map(x => x.id), [4, 2, 3, 1]);
});

test('Lưu thứ tự chủ trang thất bại thì khôi phục thứ tự cũ', async () => {
    const { app } = player();
    let sent;
    app.fetch = async (url, options) => {
        sent = [url, JSON.parse(options.body)];
        return { ok: false };
    };
    app.showToast = noop;
    const list = setupList(app, true);
    await list.drag();
    assert.deepEqual(sent, ['/?handler=Reorder', [2, 3, 1]]);
    assert.deepEqual(list.songs.map(x => x.id), [1, 2, 3]);
});

test('Tệp LRC hỗ trợ nhiều mốc, dấu hai chấm, khoảng lặng và văn bản thuần', () => {
    const { cleanLRCContent } = require('../MyPortfolio.Web/wwwroot/js/lrc-cleaner.js');
    assert.equal(cleanLRCContent('[00:05:100][00:08.20] Dòng 1\n[00:10]'),
        '[00:05:100] Dòng 1\n[00:08.20] Dòng 1\n[00:10]');
    assert.equal(cleanLRCContent('Lời chưa có thời gian'), 'Lời chưa có thời gian');
});
