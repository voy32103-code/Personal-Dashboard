// NR_BASE_URL must point to a local instance. Synthetic tracks never reach the database.
const { chromium } = require("playwright-core");
const assert = require("node:assert/strict");
const base = new URL(process.env.NR_BASE_URL);
if (!["127.0.0.1", "localhost"].includes(base.hostname)) throw Error("Local instance required");
function wave(hz) {
  const bytes = Buffer.alloc(16044);
  bytes.write("RIFF");
  bytes.writeUInt32LE(bytes.length - 8, 4);
  bytes.write("WAVEfmt ", 8);
  bytes.writeUInt32LE(16, 16);
  bytes.writeUInt16LE(1, 20);
  bytes.writeUInt16LE(1, 22);
  bytes.writeUInt32LE(8000, 24);
  bytes.writeUInt32LE(8000, 28);
  bytes.writeUInt16LE(1, 32);
  bytes.writeUInt16LE(8, 34);
  bytes.write("data", 36);
  bytes.writeUInt32LE(16000, 40);
  for (let i = 0; i < 16000; i++)
    bytes[i + 44] = 128 + Math.round(50 * Math.sin(2 * Math.PI * hz * i / 8000));
  return bytes;
}


(async () => {
  const browser = await chromium.launch({
    executablePath: process.env.NR_CHROME || "C:/Program Files/Google/Chrome/Application/chrome.exe",
    args: ["--mute-audio", "--disable-gpu"]
  });
  try {
    const p = await browser.newPage();
    p.setDefaultTimeout(8000);
    const errors = [], counts = [], requests = [];
    p.on("pageerror", e => errors.push(e.message));
    await p.route("**/?handler=CountPlay&id=*", route => {
      counts.push(Number(new URL(route.request().url()).searchParams.get("id")));
      return route.fulfill({json: {success:true}});
    });
    await p.route("**/fixture-*.wav", async route => {
      const id = Number(route.request().url().match(/fixture-(\d+)/)[1]);
      requests.push(id);
      if (id === 2) await new Promise(r => setTimeout(r, 550));
      await route.fulfill({contentType:"audio/wav",body:wave(200 * id)});
    });
    await p.goto(base.origin);
    await p.evaluate(() => {
      window.tracksQA = [1,2,3].map(id => ({id, title:"Song " + id, audioUrl:"/fixture-" + id + ".wav"}));
      window.starts = [];
      window.addEventListener("songLoaded", () => starts.push(performance.now()));
      playMusic(tracksQA[0], tracksQA);
    });
    await p.waitForFunction(() => starts.length >= 2);
    const elapsed = await p.evaluate(() => starts[1] - starts[0]);
    console.log("Interval between track starts with a 2s intro and 550ms network delay:", Math.round(elapsed), "ms");
    const handoff = await p.evaluate(() => [audio.currentTime, audio.paused, audio.volume,
      document.querySelectorAll('#audio-player').length, audio === document.getElementById("audio-player")]);
    console.log("Seconds already playing at handoff:", handoff[0]);
    assert.ok(handoff[0] > 0.025 && handoff[0] < 0.5);
    assert.deepEqual(handoff.slice(1), [false, 0.5, 1, true]);
    assert.equal(requests.filter(id => id === 2).length, 1);
    assert.deepEqual(counts, [1,2]);
    await p.waitForFunction(() => audio.volume < 0.49 && currentIndex === 1);
    await p.evaluate(() => { setVolume(0.32); togglePlay(); });
    await p.waitForTimeout(350);
    assert.deepEqual(await p.evaluate(() => [currentIndex, audio.paused, audio.volume,
      trackTransition.nextIndex()]), [1,true,0.32,null]);
    await p.evaluate(() => { audio.currentTime = 0; toggleRepeat(); togglePlay(); });
    await p.waitForFunction(() => audio.currentTime > 0.3);
    assert.equal(await p.evaluate(() => trackTransition.nextIndex()), null);
    await p.evaluate(() => { toggleRepeat(); toggleShuffle(); });
    await p.waitForFunction(() => trackTransition.nextIndex() !== null);
    const chosen = await p.evaluate(() => {
      const selected = trackTransition.nextIndex();
      toggleMute();
      nextSong();
      return selected;
    });
    await p.waitForFunction(() => starts.length >= 3);
    assert.notEqual(chosen, 1);
    assert.deepEqual(await p.evaluate(() => [currentIndex,audio.volume]), [chosen,0]);
    assert.deepEqual(counts, [1,2,chosen+1]);
    await p.evaluate(() => {
      toggleMute();
      window.nightParty = {onEnd: () => true, publish() {}};
      setPlaylist(tracksQA);
      audio.currentTime = 1.7;
    });
    await p.waitForFunction(() => audio.ended);
    assert.deepEqual(await p.evaluate(() => [audio.volume, currentIndex, trackTransition.nextIndex()]),
      [0.32,chosen,null]);
    assert.equal(counts.length, 3);
    console.log("Transition, pause, volume, seek, repeat, shuffle, play counts and follower mode passed");
    assert.deepEqual(errors, []);
  } finally {
    await browser.close();
  }
})().catch(error => {console.error(error); process.exitCode = 1;});
