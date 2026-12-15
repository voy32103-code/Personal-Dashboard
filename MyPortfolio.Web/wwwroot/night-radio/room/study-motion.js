// Register effects to study.webp's native coordinates, including the cropped decor view.
(() => {
  const { root, $, read, save } = window.roomUI;
  const art = $(".study-art");
  const canvas = $(".study-motion");
  const control = $(".motion-switch");
  const ctx = canvas.getContext("2d");
  if (!ctx) return;
  const source = new Image();
  source.src = new URL("study.webp", document.currentScript.src);
  const { sin, cos, PI, round } = Math;
  const wave = x => 0.5 + 0.5 * sin(x);
  const snap = x => round(x / 2) * 2;
  const lit = (x, y, r, rgb, strength) => {
    const gradient = ctx.createRadialGradient(x, y, 0, x, y, r);
    gradient.addColorStop(0, "rgba(" + rgb + "," + strength + ")");
    gradient.addColorStop(1, "rgba(" + rgb + ",0)");
    ctx.fillStyle = gradient;
    ctx.fillRect(x - r, y - r, r * 2, r * 2);
  };
  function sparkle(x, y, size) {
    size = round(size);
    if (size < 2) return;
    lit(x, y, size * 2.5, "255,169,55", 0.56);
    ctx.fillStyle = "#ffd67e";
    ctx.fillRect(x - size, y - 1, size * 2, 2);
    ctx.fillRect(x - 1, y - size, 2, size * 2);
    ctx.fillStyle = "#fffadd";
    ctx.fillRect(x - 2, y - 2, 4, 4);
  }
  const bulbs = [[834,309],[930,359],[986,369],[1041,356],[1099,366],[1150,333]];
  const flats = [[730,156],[773,158],[752,231],[918,164],[898,162],[938,272],
    [995,303],[1068,157],[1056,142],[1073,164],[1095,303],[1178,230],[1234,138],[1254,163]];
  const panes = new Path2D();
  for (const [x,w] of [[654,163],[834,132],[988,137],[1141,143]]) panes.rect(x,26,w,151);
  // The lower panes are partly hidden by the plants, flowers and desk lamp.
  panes.moveTo(654,192);
  for (const [x,y] of [[817,192],[817,274],[773,272],[721,284],[685,311],[654,285]]) panes.lineTo(x,y);
  panes.closePath();
  panes.rect(834,192,132,108);
  panes.rect(900,300,66,39);
  panes.rect(988,192,137,144);
  panes.rect(1141,192,143,45);
  panes.rect(1141,237,49,62);
  const drops = Array.from({length: 155}, () => ({
    x: Math.random() * 770, y: Math.random() * 370,
    speed: 135 + Math.random() * 265, length: 4 + Math.random() * 13
  }));
  function outside(t, sunset) {
    ctx.save();
    ctx.clip(panes);
    if (!sunset) {
      flats.forEach(([x,y],i) => {
        const k = wave(t * (0.62 + i % 3 * 0.14) + i * 13);
        if (k < 0.65) return;
        ctx.globalAlpha = (k - 0.65) * 2;
        lit(x, y, 16, "255,143,79", 0.9);
        ctx.fillStyle = "#ffe08d";
        ctx.fillRect(x - 2, y - 5, 4, 10);
      });
      for (const d of drops) {
        const y = (d.y + t * d.speed) % 370;
        const x = 618 + d.x - y * 0.32;
        ctx.fillStyle = "#a1efff";
        ctx.globalAlpha = d.speed / 760;
        for (let k = 0; k < d.length; k += 4)
          ctx.fillRect(snap(x + k * 0.32), snap(y - k), 2, 5);
        ctx.fillStyle = "#edffff";
        ctx.fillRect(snap(x), snap(y), 2, 3);
      }
      // Beads on the inside of the window move more slowly than the distant rain.
      for (let i = 0; i < 20; i++) {
        const y = (i * 193 + t * (9 + i % 4 * 3)) % 360;
        const x = 655 + (i * 73) % 625 + snap(1.6 * sin(y / 15));
        ctx.globalAlpha = 0.38;
        ctx.fillStyle = "#dafaff";
        ctx.fillRect(x, snap(y), 3, 5);
        ctx.fillRect(x, snap(y - 6), 1, 8);
      }
    } else {
      for (let i = 0; i < 18; i++) {
        ctx.globalAlpha = wave(t * 2 + i);
        sparkle(663 + (i * 83 % 607), 58 + (i * 67 % 229), 3 + 2 * sin(t + i));
      }
    }
    ctx.restore();
  }

  function lighting(t, lamp) {
    const strength = wave(t * 1.9) * 0.08 + wave(t * 3.6) * 0.04;
    lit(lamp ? 522 : 634, lamp ? 480 : 359, 180, "255,176,59", 0.07 + strength);
    for (let i = 0; i < 22; i++) {
      const h = (i * 73 + t * (10 + i % 5 * 2)) % 162;
      const y = 533 - h;
      const x = (lamp ? 528 : 626) + sin(i * 29) * (118 - h / 2) + 6 * sin(t + i);
      ctx.globalAlpha = sin(PI * h / 162) * (0.35 + 0.5 * wave(t * 3 + i));
      ctx.fillStyle = "#fff0a4";
      ctx.fillRect(snap(x), snap(y), i % 2 + 2, i % 2 + 2);
    }
    ctx.globalAlpha = 1;
    bulbs.forEach(([x,y],i) => {
      const pulse = wave(t * 2.4 - i * 0.84);
      lit(x,y,22 + 31 * pulse,"255,159,33",0.12 + pulse * 0.48);
      lit(x,y,12,"255,255,197",pulse);
    });
    sparkle(305,85,5 + 15 * wave(t * 2.7));
    sparkle(1496,332,4 + 13 * wave(t * 2.9 + 2));
    sparkle(1535,310,4 + 16 * wave(t * 2.3 - 2));
    sparkle(312,62,7 * sin(t * 2.7));
    sparkle(1516,346,8 * sin(t * 2.3));
  }

  // Sample the wall either side of the painted steam once, leaving the mug and rim intact.
  const wall = document.createElement("canvas");
  wall.width = 62;
  wall.height = 82;
  const patch = wall.getContext("2d");
  function prepareWall() {
    for (let i = 0; i < 62; i++) {
      patch.drawImage(source, 604 - i % 13, 413, 1, 82, i, 0, 1, 82);
      patch.globalAlpha = i / 61;
      patch.drawImage(source, 677 - i % 13, 413, 1, 82, i, 0, 1, 82);
      patch.globalAlpha = 1;
    }
  }
  function coffee(t) {
    ctx.drawImage(wall, 604, 413);
    for (let s = 0; s < 2; s++) {
      const phase = t * 2.35 + s * 0.68;
      for (let j = 0; j < 48; j++) {
        const u = j / 48;
        const x = 626 + 15 * s + sin(phase + u * 8) * (2 + 12 * u) + 5 * u * sin(t);
        const w = round((1 - u) * (3.8 + 1.8 * sin(phase + u * 8)) + 0.5);
        ctx.globalAlpha = Math.min(0.92, 1.65 * (1 - u)) * (0.91 + 0.09 * sin(phase + u * 6));
        ctx.fillStyle = s ? "#ffd89a" : "#ffe3a6";
        ctx.fillRect(snap(x) - w, 496 - j * 2, w * 2 + 1, 2);
      }
    }
    ctx.globalAlpha = 1;
  }

  const heart = ["0110110","1221221","1222221","1222221","0122210","0012100","0001000"];
  function pixelHeart(x,y,size) {
    heart.forEach((row,j) => {
      for (let i = 0; i < row.length; i++) {
        if (row[i] === "0") continue;
        ctx.fillStyle = row[i] === "1" ? "#ab4265" : i === 2 && j === 1 ? "#fff8e0" : "#ff8a9b";
        ctx.fillRect(x + i * size, y + j * size, size, size);
      }
    });
  }

  const back = new Path2D("M1079 474 Q1125 451 1178 479 Q1225 498 1225 551 L1181 561 L1116 540 Z");
  function mochi(t, pet) {
    // Lift the shoulder and rib cage on inhalation. The sleeping head, paws and tail stay put.
    const breath = round(5 * wave(t * 1.68));
    if (breath) {
      ctx.save();
      ctx.clip(back);
      ctx.drawImage(source,1077,447,155,124,1077,447 - breath,155,124);
      ctx.restore();
    }
    for (let i = 0; i < 2; i++) {
      const age = (t * 0.43 + i * 0.5) % 1;
      const x = snap((pet ? 1002 : 1015) - age * 53 + 7 * sin(age * 7));
      const y = snap(493 - age * 85);
      ctx.globalAlpha = Math.min(1, sin(PI * age) * 1.6);
      if (pet) pixelHeart(x,y,3 + i);
      else {
        const step = age > 0.46 ? 4 : 3;
        for (const [ink, offset] of [["#622343",2],["#ffedb2",0]]) {
          ctx.fillStyle = ink;
          ctx.fillRect(x, y + offset, 5 * step, step);
          ctx.fillRect(x, y + 4 * step + offset, 5 * step, step);
          for (let j = 1; j < 4; j++)
            ctx.fillRect(x + step * (4 - j), y + offset + j * step, step, step);
        }
      }
    }
    ctx.globalAlpha = 1;
  }

  function equipment(t, playing, hover) {
    const blink = t % 5.2 < 0.19 || (t % 13.2 > 4 && t % 13.2 < 4.15);
    if (hover || blink) {
      for (const x of [346, 378]) {
        ctx.drawImage(source, x - 19, 455, 11, 32, x - 8, 455, 16, 32);
        ctx.fillStyle = "#84ffbe";
        ctx.fillRect(x - 8, 471, 16, 4);
        if (hover) {
          ctx.fillRect(x - 5, 467, 10, 4);
          ctx.fillStyle = "#fe9aa1";
          ctx.fillRect(x === 346 ? 322 : 390, 485, 9, 4);
        }
      }
    }
    lit(357,478,84,"82,255,192",0.04 + wave(3.1*t)*0.05);
    if (!playing) return;
    lit(223,143,66,"255,183,75",0.23);
    for (let i = 0; i < 7; i++) {
      const h = 1 + round(3 * wave(t * (6 + i % 3) + i * 7.4));
      for (let j = 0; j < h; j++) {
        ctx.fillStyle = j < 3 ? "#adffcf" : "#ffbc74";
        ctx.fillRect(207 + i * 5,146 - j * 3,3,2);
      }
    }
    for (let i = 0; i < 2; i++) {
      const age = (t * 0.55 + i * 0.5) % 1;
      ctx.globalAlpha = sin(PI * age);
      ctx.fillStyle = i ? "#ffc376" : "#9bf5da";
      const x = snap(246 + age * 47 + 6 * sin(age * 7));
      const y = snap(93 - age * 75);
      ctx.fillRect(x,y,5,18);
      ctx.fillRect(x,y,12,5);
      ctx.fillRect(x-8,y+14,11,8);
    }
    ctx.globalAlpha = 1;
  }

  const reduced = matchMedia("(prefers-reduced-motion: reduce)");
  let localPause = read("motionPaused", false);
  let paused = localPause || document.documentElement.dataset.sceneMotion === "off";
  let frame, previous, elapsed = 0, visible = false;
  function draw() {
    ctx.clearRect(0,0,canvas.width,canvas.height);
    outside(elapsed, art.dataset.tone === "1");
    lighting(elapsed, art.classList.contains("custom-lamp"));
    coffee(elapsed);
    mochi(elapsed, $(".spot-cat").matches(":hover, :focus-visible"));
    equipment(elapsed, document.body.classList.contains("is-playing"),
      $(".spot-computer").matches(":hover, :focus-visible"));
  }
  function tick(now) {
    if (now - previous >= 32) {
      elapsed += Math.min(0.12, (now - previous) / 1000);
      previous = now;
      draw();
    }
    frame = requestAnimationFrame(tick);
  }
  function sync() {
    cancelAnimationFrame(frame);
    control.dataset.paused = String(paused);
    control.title = paused ? "Bật chuyển động trong phòng" : "Dừng chuyển động trong phòng";
    control.setAttribute("aria-label", control.title);
    if (!visible || paused || document.hidden || document.body.classList.contains("radio-open")) return;
    previous = performance.now();
    frame = requestAnimationFrame(tick);
  }
  source.decode().then(() => {
    prepareWall();
    control.hidden = false;
    control.onclick = () => {
      localPause = !paused;
      save("motionPaused", localPause);
      const globalToggle = document.querySelector("#nr-themes [data-scene-motion]");
      if (!localPause && globalToggle?.getAttribute("aria-pressed") === "false" && !reduced.matches)
        globalToggle.click();
      paused = localPause;
      sync();
    };
    let enabled = document.documentElement.dataset.sceneMotion;
    window.addEventListener("night-motion", () => {
      const mode = document.documentElement.dataset.sceneMotion;
      if (mode === enabled) return;
      enabled = mode;
      paused = localPause || mode === "off";
      sync();
    });
    new IntersectionObserver(([entry]) => {
      visible = entry.isIntersecting;
      sync();
    }).observe(canvas);
    new MutationObserver(sync).observe(document.body,{attributes:true,attributeFilter:["class"]});
    new MutationObserver(() => {
      if (paused && elapsed) draw();
    }).observe(art,{attributes:true,attributeFilter:["data-tone","class"]});
    document.addEventListener("visibilitychange", sync);
    sync();
  }).catch(() => { canvas.hidden = true; });
})();
