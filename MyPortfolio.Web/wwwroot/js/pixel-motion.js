// Artwork coordinates are independent of the viewport. Only transparent light,
// weather and small sprites are drawn. All links, text and hit targets stay in Razor.
(() => {
  const { sin, cos, PI, round, max, min } = Math;
  const wave = (angle) => (1 + sin(angle)) / 2;
  const stages = new Map();
  const room = document.querySelector(".studio-room");
  const reduce = matchMedia("(prefers-reduced-motion: reduce)");
  let frame,
    previous,
    seconds = 0,
    reaction = -1,
    reactedAt = -10;
  let ctx, t, playing, theme;

  function rect(x, y, w, h, color) {
    ctx.fillStyle = color;
    ctx.fillRect(round(x), round(y), w, h);
  }
  function glow(x, y, r, alpha, color = "255,172,59") {
    const g = ctx.createRadialGradient(x, y, 0, x, y, r);
    g.addColorStop(0, "rgba(" + color + "," + alpha + ")");
    g.addColorStop(1, "rgba(" + color + ",0)");
    ctx.fillStyle = g;
    ctx.fillRect(x - r, y - r, r * 2, r * 2);
  }
  function garland(points, r = 17) {
    points.forEach(([x, y], i) => {
      const k = wave(t * 2.3 - i * 0.91);
      glow(x, y, r * (0.82 + k * 0.55), 0.16 + 0.52 * k);
      glow(x, y, r / 3, k, "255,249,188");
    });
  }
  function sparkle(x, y, r, phase = 0) {
    const size = round(r * max(0, sin(t * 1.95 + phase)) ** 3);
    if (size < 2) return;
    glow(x, y, size * 2, 0.48);
    rect(x - size, y, size * 2 + 1, 1, "#ffce88");
    rect(x, y - size, 1, size * 2 + 1, "#fff4b5");
    rect(x - 1, y - 1, 3, 3, "#fffde8");
  }
  function lamp(x, y, r) {
    glow(x, y, r, 0.09 + wave(t * 1.5) * 0.11 + wave(t * 3.2) * 0.025);
    for (let i = 0; i < 13; i++) {
      const p = (i * 0.36 + t * (0.09 + (i % 3) * 0.025)) % 1;
      ctx.globalAlpha = sin(p * PI) * (0.35 + 0.55 * wave(t * 3 + i));
      const side = (0.85 - p * 0.59) * sin(14 * i) + 0.06 * cos(t * 1.3 + i);
      const size = max(1, round(r / 63));
      rect(x + r * side, y + r * (1.15 - p), size, size, "#ffefa7");
    }
    ctx.globalAlpha = 1;
  }
  // Each streak falls on the same wind vector. Sills and foreground objects occlude it.
  const paths = new Map();
  function rain(path, x, y, w, h, density = 1) {
    if (!paths.has(path)) paths.set(path, new Path2D(path));
    ctx.save();
    ctx.clip(paths.get(path));
    const unit = max(1, round(w / 290));
    for (let i = 0; i < w * 0.26 * density; i++) {
      const depth = (i * 0.618034) % 1;
      const dy = (t * (0.56 + depth * 1.21) + i * 0.471) % 1;
      const dx = (1 + i * 0.7317 - (dy * h * 0.28) / w) % 1;
      ctx.globalAlpha = 0.22 + depth * 0.48;
      const px = x + w * dx,
        py = y + dy * h;
      for (let j = 0; j < 2 + depth * 3; j++)
        rect(px + j * unit, py - j * 3 * unit, unit, 3 * unit, j ? "#84cdff" : "#dcf9ff");
    }
    ctx.restore();
  }
  function windows(points) {
    points.forEach(([x, y], i) => {
      const k = wave(t * (0.65 + 0.08 * (i % 4)) + i * 9.8);
      if (k < 0.45) return;
      glow(x, y, 8, k - 0.4);
      ctx.globalAlpha = k - 0.45;
      rect(x - 1, y - 2, 3, 5, "#ffeaab");
      ctx.globalAlpha = 1;
    });
  }
  // Let the existing painted steam thin into small curls above the cup.
  function vapor(x, y, h) {
    const step = max(1, round(h / 36));
    for (let i = 0; i < 2; i++) {
      for (let j = 0; j < 38; j++) {
        const p = j / 38;
        const phase = p * 9 - t * 2.6 + i * 1.1;
        const dx = h * ((i - 0.5) * 0.16 + sin(phase) * (0.04 + 0.105 * p) + p * 0.09 * cos(t));
        ctx.globalAlpha = (0.2 + 0.42 * wave(phase)) * (1 - p);
        rect(x + dx, y - h * p, step * 2, step + 1, "#ffe4be");
      }
    }
    ctx.globalAlpha = 1;
  }

  const shapes = {
    heart: ["0110110", "1221221", "1322221", "1222221", "0122210", "0012100", "0001000"],
    note: [
      "00001111",
      "00001111",
      "00001000",
      "00001000",
      "01111000",
      "11111000",
      "11110000",
      "01100000",
    ],
    fish: [
      "000001100000",
      "000112211001",
      "001222222112",
      "012232222222",
      "001222222112",
      "000112211001",
      "000001100000",
    ],
    ball: [
      "00111100",
      "01222210",
      "12223221",
      "12232221",
      "12322231",
      "12222321",
      "01233210",
      "00111100",
    ],
  };
  function stamp(name, x, y, unit, color = "#ff95ad") {
    const palette = ["", name === "note" ? color : "#973f68", color, "#fff5cd"];
    shapes[name].forEach((row, j) => {
      for (let i = 0; i < row.length; i++)
        if (row[i] !== "0") rect(x + unit * i, y + unit * j, unit, unit, palette[row[i]]);
    });
  }
  function float(name, x, y, size, height, phase = 0, color) {
    const p = (t * 0.44 + phase) % 1;
    ctx.globalAlpha = sin(p * PI);
    stamp(name, x + sin(p * 6 + phase) * size * 3 + p * size * 5, y - height * p, size, color);
    ctx.globalAlpha = 1;
  }
  function snooze(x, y, unit) {
    for (let i = 0; i < 2; i++) {
      const p = (t * 0.37 + i * 0.5) % 1;
      const s = unit * (p > 0.47 ? 1.2 : 1);
      const px = x + unit * (sin(p * 7) * 2 - p * 14),
        py = y - unit * 24 * p;
      ctx.globalAlpha = sin(PI * p) * 0.95;
      for (const [dy, color] of [
        [1, "#702748"],
        [0, "#ffebb9"],
      ]) {
        rect(px, py + dy, s * 5, s, color);
        rect(px, py + dy + 4 * s, s * 5, s, color);
        for (let k = 1; k < 4; k++) rect(px + (4 - k) * s, py + dy + k * s, s, s, color);
      }
    }
    ctx.globalAlpha = 1;
  }
  function equalizer(x, y, n, s) {
    if (!playing) return;
    for (let i = 0; i < n; i++) {
      const level = 1 + round(wave(t * (6 + (i % 4)) + i * 1.7) * 3);
      for (let j = 0; j < level; j++)
        rect(x + i * 3 * s, y - j * 2 * s, 2 * s, s, j === 3 ? "#ffbd78" : "#a3ffd7");
    }
  }

  function town() {
    rain("M31 4H621V254H480L281 268H30Z", 30, 3, 590, 260, 1.55);
    windows([
      [92, 105],
      [116, 83],
      [146, 120],
      [154, 118],
      [203, 103],
      [255, 71],
      [280, 96],
      [303, 84],
      [329, 68],
      [368, 70],
      [376, 102],
      [413, 69],
      [463, 81],
      [510, 79],
      [563, 112],
      [587, 124],
    ]);
    // Moving light on the river, with broken reflections under the bridge and boat.
    const x = 412 + 90 * ((t / 27) % 1),
      y = 118 + 5 * sin((x - 413) / 23);
    ctx.save();
    ctx.clip(water);
    for (let i = 0; i < 104; i++) {
      const p = (i * 0.73443) % 1;
      const py = 100 + ((i * 17.43) % 74);
      const px = 400 + p * 119 + sin(t * 1.8 + i) * 3;
      ctx.globalAlpha = 0.1 + wave(t * 3.3 + i * 23) * 0.65;
      rect(
        px,
        py,
        2 + round(p * 5),
        1,
        Math.abs(px - 468) < 10 ? "#ffd78a" : i % 2 ? "#efa6ff" : "#97cdff",
      );
    }
    ctx.globalAlpha = 1;
    rect(x - 6, y, 13, 2, "#332855");
    rect(x - 3, y - 2, 7, 2, "#ffce6d");
    rect(x, y - 4, 1, 2, "#fffac6");
    glow(x, y, 8, 0.52);
    for (let i = 0; i < 7; i++)
      rect(x - 2 + 2 * sin(t * 4 + i), y + 4 + i * 2, 2 + (i % 4), 1, "#ffd67794");
    ctx.restore();
    // Puddles and scooters on the wet street.
    for (let i = 0; i < 17; i++) {
      const p = (i * 0.749 + t * 0.83) % 1;
      ctx.globalAlpha = (1 - p) * 0.72;
      const px = 127 + ((i * 37) % 112),
        py = 260 + ((i * 13) % 31);
      rect(px - 6 * p, py, round(12 * p), 1, "#ffbeaa");
      rect(px - 4 * p, py + 2, round(8 * p), 1, "#bbc7ff");
    }
    ctx.globalAlpha = 1;
    for (const px of [137, 429]) glow(px, 25, 7, 0.78 * wave(t * 3), "255,103,154");
    sparkle(327, 12, 4);
    sparkle(211, 39, 3, 3);
    garland(
      [
        [10, 185],
        [27, 226],
        [12, 274],
        [387, 291],
        [426, 301],
        [480, 293],
        [515, 288],
        [619, 195],
      ],
      14,
    );
    garland(
      [
        [111, 243],
        [166, 279],
        [197, 261],
        [190, 196],
        [249, 231],
        [557, 121],
      ],
      11,
    );
    if (playing) float("note", 304, 187, 1.5, 36, 0, "#fff09e");
  }
  const water = new Path2D(
    "M405 101L471 98H508L512 117Q439 143 517 149L509 173L473 157L464 134L406 133Z",
  );

  function focus() {
    rain(
      "M212 3H291V76H212ZM300 3H372V76H300ZM383 3H457V76H383ZM465 3H537V76H465ZM224 84H291V117H224ZM300 84H372V145H323L300 123ZM383 84H457V156H383ZM465 84H537V124L475 148H465Z",
      212,
      2,
      325,
      158,
    );
    lamp(201, 137, 54);
    vapor(457, 243, 63);
    garland(
      [
        [304, 140],
        [333, 153],
        [369, 163],
        [404, 171],
        [433, 176],
        [457, 160],
      ],
      15,
    );
    snooze(78, 204, 1.5);
    const running = room.hasAttribute("data-focusing");
    glow(303, 241, 118, running ? 0.08 + wave(t * 1.75) * 0.1 : 0.04, "192,132,255");
    for (let i = 0; i < 7; i++) {
      const k = running ? wave(t * 4 - i * 0.82) : 0.25;
      rect(245 + i * 4, 165, 2, 7, k > 0.65 ? "#ffdb98" : "#b76780");
    }
    if (running) sparkle(494, 274, 5, 1.6);
  }
  function kitten() {
    rain("M364 0H474V69H435L399 106H364ZM478 0H561V43L478 78Z", 363, 0, 199, 103, 1.3);
    lamp(131, 50, 72);
    garland(
      [
        [394, 5],
        [450, 30],
        [503, 44],
      ],
      17,
    );
    glow(311, 62, 31, 0.45 * wave(t * 3), "255,101,161");
    glow(333, 86, 22, 0.45 * wave(t * 3 + 2), "255,148,164");
    for (let i = 0; i < 3; i++) sparkle(431 + 10 * i, 85 + i * 10, 5, 1.7 * i);
    // An action is emitted only after the care rules have accepted it.
    const age = t - reactedAt;
    if (age < 0 || age > 2.4) {
      float("heart", 334, 67, 2, 58);
      return;
    }
    const p = age / 2.4;
    ctx.globalAlpha = min(1, 8 * (1 - p));
    if (reaction === 0 && p < 0.64) {
      const q = p / 0.64;
      stamp("fish", 480 - 169 * q, 272 - 104 * q - 82 * sin(q * PI), 3, "#ffd26f");
    } else if (reaction === 2) {
      const bounce = Math.abs(sin(PI * 3 * p)) * (1 - p);
      stamp("ball", 452 + 42 * sin(p * PI), 325 - 205 * bounce, 4, "#ec99eb");
      sparkle(436, 143, 9);
    } else {
      for (let j = 0; j < 5; j++) {
        const q = (p + j / 5) % 1;
        ctx.globalAlpha = sin(q * PI) * (1 - p * p);
        stamp("heart", 131 + j * 52 + sin(q * 6) * 11, 173 - 139 * q, 2 + (j % 3));
      }
    }
    ctx.globalAlpha = 1;
  }
  function computer() {
    lamp(619, 96, 41);
    vapor(28, 231, 51);
    const k = wave(t * 3.2);
    glow(506, 269, 13, 0.4 + 0.45 * k);
    rect(501, 267, 9, 3, k > 0.5 ? "#fff29b" : "#ffd57a");
    sparkle(47, 127, 5, 2);
    sparkle(12, 150, 4, 3);
    snooze(615, 231, 1.4);
  }
  function listening() {
    rain(
      "M258 44H327V107H258ZM334 44H404V107H334ZM411 44H473V107H411ZM480 44H548V107H480ZM276 114H327V145H276ZM334 114H404V143H334ZM411 114H473V161H411ZM480 114H542V124L480 151Z",
      258,
      44,
      290,
      120,
    );
    lamp(42, 154, 48);
    garland(
      [
        [361, 20],
        [394, 30],
        [431, 32],
        [461, 24],
        [507, 21],
        [543, 30],
        [246, 128],
        [432, 179],
        [457, 173],
        [480, 172],
        [501, 168],
      ],
      13,
    );
    glow(365, 292, 31, 0.45 + wave(t * 4 + sin(t * 6)) * 0.27);
    vapor(275, 270, 32);
    vapor(421, 279, 33);
    snooze(185, 319, 1.2);
    equalizer(321, 266, 6, 1);
    if (playing) {
      float("note", 324, 240, 2, 77, 0, "#ffdf76");
      float("note", 356, 240, 1.5, 65, 0.48, "#80ffd6");
      glow(329, 270, 47, 0.13 + wave(t * 6) * 0.12, "255,129,201");
    }
    float("heart", 299, 151, 1.5, 43, 0.4);
  }

  // The five alternate skylines are already animated inside the SVG window clips.
  // Keep the foreground in the same coordinates when the user changes the sky.
  function hero() {
    lamp(299, 137, 59);
    vapor(314, 188, 43);
    snooze(448, 217, 1.6);
    garland(
      [
        [397, 123],
        [444, 151],
        [469, 155],
        [495, 149],
        [521, 155],
        [544, 140],
      ],
      17,
    );
    sparkle(172, 115, 4, 2);
    sparkle(281, 267, 5);
    if (theme === "rain")
      windows([
        [341, 112],
        [365, 93],
        [450, 112],
        [587, 53],
        [567, 93],
      ]);
    if (playing) float("note", 247, 184, 1.5, 49, 0, "#94ffdb");
  }
  function radio() {
    lamp(244, 438, 120);
    vapor(271, 561, 100);
    snooze(633, 610, 3.3);
    garland(
      [
        [461, 382],
        [566, 454],
        [615, 465],
        [670, 451],
        [726, 460],
        [765, 431],
      ],
      32,
    );
    sparkle(110, 221, 7, 3);
    sparkle(387, 656, 9, 0.3);
    if (theme === "rain")
      windows([
        [405, 216],
        [425, 216],
        [666, 378],
        [800, 295],
        [880, 181],
      ]);
    if (playing) {
      float("note", 160, 540, 3, 109, 0, "#ffc579");
      float("note", 186, 544, 2.5, 98, 0.52, "#94ffdb");
    }
  }
  function letter(mobile) {
    if (mobile) {
      rain("M488 0H875V60L784 90L563 96L493 61Z", 487, 0, 388, 99);
      garland(
        [
          [554, 120],
          [621, 139],
          [675, 125],
          [727, 146],
          [798, 122],
        ],
        26,
      );
      lamp(411, 78, 105);
      vapor(482, 173, 78);
      sparkle(447, 280, 9);
    } else {
      rain("M572 0H912V44L791 117L568 99Z", 574, 0, 340, 120);
      garland(
        [
          [549, 203],
          [601, 224],
          [678, 204],
          [736, 235],
          [803, 211],
        ],
        31,
      );
      lamp(448, 152, 121);
      vapor(529, 280, 97);
      sparkle(458, 419, 9);
    }
  }
  function loginLeft() {
    rain(
      "M66 227L241 255V327L98 438H66ZM265 20L402 66V240L265 220ZM425 73L508 100V267L425 245ZM266 250L408 272V449L320 466L273 389ZM426 278L509 301V433H426ZM122 24H240V214H90Z",
      65,
      0,
      450,
      450,
    );
    lamp(310, 460, 120);
    sparkle(148, 316, 7);
  }
  function loginRight() {
    snooze(192, 527, 3);
    garland(
      [
        [113, 218],
        [176, 243],
        [245, 204],
        [306, 239],
        [379, 221],
      ],
      32,
    );
    sparkle(358, 109, 8, 1.2);
    sparkle(131, 367, 6, 3.4);
  }
  function lost() {
    rain(
      "M506 3H648V144H506ZM665 3H805V144H665ZM822 3H958V143H822ZM506 162H646V232H506ZM665 162H805V310H665ZM822 162H957V206H822Z",
      505,
      0,
      450,
      310,
    );
    garland(
      [
        [641, 297],
        [704, 332],
        [751, 344],
        [806, 337],
        [854, 308],
      ],
      26,
    );
    lamp(355, 306, 98);
    vapor(804, 568, 73);
    glow(415, 389, 40, 0.4 * wave(t * 3), "255,208,147");
    sparkle(270, 602, 8, 1.1);
    equalizer(820, 469, 6, 2);
  }
  function library() {
    rain("M265 1H393V74H265ZM408 1H603V74H408ZM621 1H759V73H621ZM380 87H524V169H380Z", 265, 0, 495, 169);
    lamp(790, 84, 83);
    snooze(541, 134, 2.4);
    sparkle(307, 141, 6);
    equalizer(244, 105, 5, 2);
  }
  function search() {
    rain("M440 0H565V100H440ZM574 0H697V122H574ZM710 0H836V121H710Z", 440, 0, 400, 125);
    lamp(339, 64, 81);
    sparkle(222, 116, 8);
    sparkle(181, 165, 5, 2);
    windows([
      [619, 80],
      [763, 88],
      [781, 57],
    ]);
  }
  function privacy() {
    rain("M121 0H390V81H157ZM435 0H640V58H435ZM682 0H843V76H682Z", 120, 0, 735, 85);
    garland(
      [
        [123, 46],
        [209, 79],
        [267, 110],
        [565, 110],
        [637, 82],
        [770, 83],
      ],
      18,
    );
    vapor(686, 116, 113);
    sparkle(394, 170, 10);
    sparkle(151, 140, 6, 2.8);
  }
  function editor() {
    rain("M250 1H437V86H350L320 64H250ZM450 1H602V96H450ZM617 1H758V65H617Z", 250, 0, 508, 92);
    lamp(174, 84, 73);
    sparkle(651, 92, 7);
    sparkle(443, 133, 5, 2.2);
  }
  function mixer() {
    rain("M205 0H336V54H205ZM530 0H731V76H530ZM761 0H896V36H761Z", 204, 0, 697, 74);
    lamp(407, 46, 70);
    vapor(625, 99, 68);
    equalizer(240, 108, 10, 2);
    for (let i = 0; i < 2; i++) {
      const x = 451 + i * 73;
      glow(x, 93, 28, 0.37 + 0.12 * sin(t * 3 + i));
      if (playing) {
        ctx.strokeStyle = "#9a4356";
        ctx.lineWidth = 2;
        ctx.beginPath();
        ctx.moveTo(x, 105);
        ctx.lineTo(x + 15 * sin(t * 5 + i), 90);
        ctx.stroke();
      }
    }
  }
  function project() {
    rain(
      "M504 8H655V144H504ZM671 8H852V142H671ZM504 167H641V251H504ZM676 167H830V214H676Z",
      505,
      6,
      350,
      250,
    );
    garland(
      [
        [570, 288],
        [618, 316],
        [669, 295],
        [714, 272],
      ],
      24,
    );
    lamp(258, 215, 83);
    vapor(182, 460, 63);
    snooze(556, 365, 3);
    glow(358, 331, 80, 0.09 + wave(t * 2.8) * 0.13, "84,255,170");
  }

  // Recipes use the artist's coordinate system (or a proportionally scaled copy).
  const scenes = {
    "A01-Phong-dem": [640, 320, hero],
    radio: [941, 874, radio],
    town: [640, 307, town],
    focus: [548, 384, focus],
    cat: [566, 384, kitten],
    monitor: [640, 308, computer],
    party: [570, 384, listening],
    "thu-tay": [915, 561, () => letter(false)],
    "thu-tay-mobile": [940, 357, () => letter(true)],
    "thu-tren": [276, 201, () => rain("M80 74L253 0V152L64 193Z", 50, 0, 205, 197)],
    "mobile-tren": [395, 173, () => rain("M85 86L364 0V128L70 167Z", 70, 0, 295, 167)],
    "dang-nhap-trai": [518, 761, loginLeft],
    "dang-nhap-phai": [518, 761, loginRight],
    "meo-roi-bang": [1008, 762, lost],
    "ke-bang": [982, 220, library],
    "tim-kiem": [922, 224, search],
    "bao-mat": [943, 298, privacy],
    "ban-mix": [908, 150, mixer],
    "bien-tap": [920, 203, editor],
    "du-an-du-phong": [872, 590, project],
    "delete-left": [
      406,
      760,
      () => {
        rain("M50 0H299V299H50ZM331 0H401V311H331Z", 50, 0, 351, 311);
        lamp(336, 481, 89);
        vapor(350, 648, 81);
      },
    ],
    "delete-right": [
      406,
      760,
      () => {
        sparkle(149, 257, 8);
        sparkle(293, 409, 6, 2.4);
        equalizer(175, 602, 6, 2);
      },
    ],
    "delete-top": [
      778,
      142,
      () =>
        garland(
          [
            [609, 25],
            [671, 45],
            [708, 62],
            [736, 54],
            [766, 42],
          ],
          20,
        ),
    ],
    tra: [
      318,
      174,
      () => {
        vapor(222, 80, 76);
        sparkle(107, 75, 5);
        if (playing) float("note", 120, 56, 1.5, 40, 0, "#ffd476");
      },
    ],
    wall: [
      357,
      355,
      () => {
        if (theme === "rain")
          rain("M29 54H106V180H29ZM123 50H202V180H123ZM222 50H330V180H222Z", 29, 49, 300, 139);
      },
    ],
    "delete-foot": [
      776,
      90,
      () => {
        if (playing) float("note", 91, 56, 2, 46, 0, "#ffde9d");
      },
    ],
    "privacy-top": [641, 110, () => sparkle(224, 41, 5, 0.7)],
  };

  // Reuse computed CSS cropping, including the different portrait/mobile backgrounds.
  function panel(node, pseudo, cover) {
    const layer = document.createElement("span");
    layer.className = "pixel-layer";
    layer.setAttribute("aria-hidden", "true");
    node.classList.add("pixel-stage");
    node.append(layer);
    if (cover) layer.style.zIndex = "1";
    const deck = !!node.closest(".player-bar");
    const stage = { layer, deck, visible: false, parts: [] };
    function layout() {
      if (!node.clientWidth || !node.clientHeight) return;
      const style = getComputedStyle(node, pseudo);
      if (cover) {
        Object.assign(layer.style, {
          left: cover.offsetLeft + cover.clientLeft + "px",
          top: cover.offsetTop + cover.clientTop + "px",
          width: cover.clientWidth + "px",
          height: cover.clientHeight + "px",
        });
      }
      if (pseudo) {
        Object.assign(layer.style, {
          top: style.top,
          left: style.left,
          width: style.width,
          height: style.height,
          maskImage: style.maskImage,
          maskComposite: style.maskComposite,
        });
      }
      const layers = cover
        ? [cover.src]
        : style.backgroundImage.split(/,\s*(?=url\(|linear-gradient\(|none)/);
      const sizes = style.backgroundSize.split(/,\s*(?![^()]*\))/);
      const positions = style.backgroundPosition.split(", ");
      const old = stage.parts;
      stage.parts = [];
      layers.forEach((value, i) => {
        const name =
          node.matches(".nr-scene-canvas") && deck
            ? "radio"
            : value.match(/\/([\w-]+)\.(?:png|webp)/)?.[1];
        if (!Object.hasOwn(scenes, name)) return;
        const [w, h, paint] = scenes[name];
        let part = old.find((item) => item.name === name);
        if (!part) {
          const c = document.createElement("canvas");
          c.dataset.art = name;
          const scale = cover ? min(1, max(0.25, cover.clientWidth / w)) : min(2, 1360 / w);
          c.width = round(w * scale);
          c.height = round(h * scale);
          const context = c.getContext("2d");
          if (!context) return;
          context.scale(c.width / w, c.height / h);
          part = { c, context, w, h, name, paint };
          layer.prepend(c);
        }
        stage.parts.push(part);
        const size = cover
          ? getComputedStyle(cover).objectFit
          : name === "radio"
            ? "100% 100%"
            : sizes[i % sizes.length];
        const pos = cover ? getComputedStyle(cover).objectPosition : positions[i % positions.length];
        const [x, y] = pos.split(" ");
        const [width, height = "auto"] = size.split(/\s+(?![^()]*\))/);
        const fit = size === "cover" || size === "contain";
        Object.assign(
          part.c.style,
          fit
            ? {
                objectFit: size,
                objectPosition: pos,
                left: "0",
                top: "0",
                width: "100%",
                height: "100%",
                transform: "none",
              }
            : {
                objectFit: "fill",
                left: x,
                top: y,
                width,
                height,
                transform: "translate(-" + x + ",-" + y + ")",
              },
        );
      });
      for (const item of old) if (!stage.parts.includes(item)) item.c.remove();
      schedule();
    }
    if (!stages.has(node)) stages.set(node, []);
    stages.get(node).push(stage);
    stage.layout = layout;
    resize.observe(node);
    visibility.observe(node);
    layout();
  }
  const resize = new ResizeObserver((entries) => {
    for (const e of entries) for (const s of stages.get(e.target)) s.layout();
  });
  const visibility = new IntersectionObserver((entries) => {
    for (const e of entries) for (const s of stages.get(e.target)) s.visible = e.isIntersecting;
    schedule();
  });
  let active = [];
  function schedule() {
    const expanded = document.body.classList.contains("radio-open");
    active = Array.from(stages.values())
      .flat()
      .filter((s) => s.visible && s.parts.length && s.deck === expanded);
    if (
      document.hidden ||
      reduce.matches ||
      document.documentElement.dataset.sceneMotion === "off" ||
      !active.length
    ) {
      cancelAnimationFrame(frame);
      frame = null;
    } else if (!frame) {
      previous = performance.now() - 34;
      frame = requestAnimationFrame(tick);
    }
  }
  function tick(now) {
    if (now - previous >= 32) {
      seconds += min(0.09, (now - previous) / 1000);
      previous = now;
      t = seconds;
      playing = document.body.classList.contains("is-playing");
      theme = document.documentElement.dataset.theme;
      for (const stage of active)
        for (const part of stage.parts) {
          ctx = part.context;
          ctx.clearRect(0, 0, part.w, part.h);
          part.paint();
        }
    }
    frame = requestAnimationFrame(tick);
  }
  for (const node of document.querySelectorAll(
    ".nr-scene-canvas,.nr-tea,.letter aside,.inbox-art,.nr-login,.confirmation,.town,.computer," +
      ".focus-space .painting,.mochi .painting,.listening .painting",
  ))
    panel(node);
  for (const node of document.querySelectorAll(".mast,.signal")) panel(node, "::before");
  for (const node of document.querySelectorAll(".mast-privacy")) panel(node, "::after");
  for (const node of document.querySelectorAll(".nr-hero-art .nr-scene-canvas")) panel(node, "::before");
  for (const cover of document.querySelectorAll(
    ".album img[data-fallback],.cover-link img[data-fallback]",
  )) {
    const check = () => {
      if (cover.src.endsWith(cover.dataset.fallback) && !stages.has(cover.parentElement))
        panel(cover.parentElement, null, cover);
    };
    cover.addEventListener("load", check);
    if (cover.complete) check();
  }
  room?.addEventListener("mochi-care", (e) => {
    if (reduce.matches || document.documentElement.dataset.sceneMotion === "off") return;
    reaction = e.detail;
    reactedAt = seconds;
  });
  window.addEventListener("night-motion", schedule);
  window.addEventListener("resize", () => {
    for (const group of stages.values()) for (const stage of group) stage.layout();
  });
  document.addEventListener("visibilitychange", schedule);
  new MutationObserver(schedule).observe(document.body, {
    attributes: true,
    attributeFilter: ["class"],
  });
})();
