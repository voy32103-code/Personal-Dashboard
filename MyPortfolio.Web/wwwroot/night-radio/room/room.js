(() => {
  const root = document.querySelector(".studio-room");
  const $ = (selector) => root.querySelector(selector);
  const all = (selector) => [...root.querySelectorAll(selector)];
  const tracks = JSON.parse(document.getElementById("room-tracks").textContent);
  setPlaylist(tracks);
  window.startRoomTrack = () => {
    if (playlist.length) playMusic(playlist[0], playlist);
    else showToast("Kệ băng chưa có bài hát.");
  };
  window.dispatchEvent(new CustomEvent("nrx-track"));

  const prefix = "night.room.v1." + root.dataset.scope + ".";
  function read(key, fallback) {
    try {
      return JSON.parse(localStorage.getItem(prefix + key)) ?? fallback;
    } catch {
      return fallback;
    }
  }
  function save(key, data) {
    try {
      localStorage.setItem(prefix + key, JSON.stringify(data));
      return true;
    } catch {
      showToast("Trình duyệt chặn lưu. Thay đổi chỉ có trong lần mở này.");
      return false;
    }
  }

  const choices = {
    lamp: ["Đèn bàn", "Đèn nấm", "Trăng non", "Hoa sen", "Đèn lồng", "Ánh sao"],
    plant: ["Trầu bà", "Lá mùa thu", "Lá bạc hà"],
    chair: ["Ghế mận", "Ghế xanh đêm", "Ghế hồng đào"],
  };
  const colors = { plant: [0, -45, 79], chair: [0, -96, 43] };
  let saved = read("decor", {}),
    draft,
    kind = "lamp";
  saved = Object.fromEntries(
    ["lamp", "plant", "chair", "tone"].map((k) => [
      k,
      Number.isInteger(saved[k]) &&
      saved[k] >= 0 &&
      saved[k] < (choices[k]?.length || 3)
        ? saved[k]
        : 0,
    ]),
  );
  function paint() {
    const art = $(".study-art");
    art.dataset.tone = draft.tone;
    art.classList.toggle("custom-lamp", !!draft.lamp);
    $(".lamp-art").style.backgroundImage = draft.lamp
      ? "url(/night-radio/room/light-" + draft.lamp + ".webp)"
      : "";
    for (const k of ["plant", "chair"])
      $("." + k).style.filter = "hue-rotate(" + colors[k][draft[k]] + "deg)";
    for (const b of all("[data-tone]"))
      b.setAttribute("aria-pressed", +b.dataset.tone === draft.tone);
    for (const b of all("[data-kind]"))
      b.setAttribute("aria-pressed", b.dataset.kind === kind);
    for (const b of all("[data-option]"))
      b.setAttribute("aria-pressed", +b.dataset.option === draft[kind]);
    $("#selection").textContent = choices[kind][draft[kind]];
  }
  function samples() {
    $(".samples").replaceChildren(
      ...choices[kind].map((title, i) => {
        const b = document.createElement("button");
        b.dataset.option = i;
        b.title = title;
        b.setAttribute("aria-label", title);
        const img = document.createElement("img");
        img.alt = "";
        img.src =
          "/night-radio/room/" +
          (kind === "lamp"
            ? i
              ? "light-" + i
              : "desk-lamp"
            : kind === "plant"
              ? "vine"
              : "seat") +
          ".webp";
        if (colors[kind])
          img.style.filter = "hue-rotate(" + colors[kind][i] + "deg)";
        b.append(img);
        b.onclick = () => {
          draft[kind] = i;
          paint();
        };
        return b;
      }),
    );
    paint();
  }
  for (const b of all("[data-kind]"))
    b.onclick = () => {
      kind = b.dataset.kind;
      samples();
    };
  for (const b of all("[data-tone]"))
    b.onclick = () => {
      draft.tone = +b.dataset.tone;
      paint();
    };
  $("#save-room").onclick = () => {
    saved = { ...draft };
    if (save("decor", saved)) showToast("Đã lưu căn phòng.");
    navigate("/Room");
  };

  const clamp = (n) => Math.min(10, Math.max(0, n));
  const initial = [7, 8, 9],
    state = read("mochi", initial);
  let stats = initial.map((v, i) =>
    Number.isInteger(state[i]) ? clamp(state[i]) : v,
  );
  function care(message) {
    $("#mood").textContent = message;
    all("meter").forEach((el, i) => {
      el.value = stats[i];
      el.nextElementSibling.value = stats[i] + "/10";
    });
  }
  care("Đang vui vẻ");
  all("[data-care]").forEach(
    (button, i) =>
      (button.onclick = () => {
        if (i === 2 && (!stats[0] || !stats[1]))
          return care("Mochi cần ăn và nghỉ một chút.");
        stats = stats.map((v, j) =>
          clamp(
            v +
              [
                [3, 1, 1],
                [0, 2, 1],
                [-1, -2, 2],
              ][i][j],
          ),
        );
        care(
          [
            "Meo! Ngon quá!",
            "Mochi lim dim, kêu rừ rừ…",
            "Bắt được cuộn len rồi!",
          ][i],
        );
        save("mochi", stats);
        all("[data-care]").forEach((b) =>
          b.setAttribute("aria-pressed", b === button),
        );
        if (!matchMedia("(prefers-reduced-motion: reduce)").matches)
          $(".mochi .painting").animate(
            [
              { transform: "none" },
              {
                transform: [
                  "scale(1.04)",
                  "rotate(-2deg)",
                  "translateY(-12px)",
                ][i],
              },
              { transform: "none" },
            ],
            360,
          );
      }),
  );

  function computer() {
    const id = new URL(location.href).searchParams.get("id");
    const selected =
      all("[data-file]").find((a) => a.dataset.file === id) || $("[data-file]");
    $(".files").classList.toggle("detail", !!id && !!selected);
    for (const a of all("[data-file]"))
      a.setAttribute("aria-pressed", a === selected);
    for (const el of all("[data-project]"))
      el.hidden = el.dataset.project !== selected?.dataset.file;
  }
  function time() {
    $("time").textContent = new Date().toLocaleTimeString("vi-VN", {
      hour: "2-digit",
      minute: "2-digit",
    });
  }
  time();
  setInterval(time, 10000);
  document.addEventListener("visibilitychange", () =>
    root.classList.toggle("sleep", document.hidden),
  );

  const titles = {
    home: "Căn phòng",
    decor: "Trang trí",
    mochi: "Mochi",
    computer: "Máy tính",
    focus: "Tập trung",
    map: "Phố đêm",
    listen: "Nghe chung",
  };
  let opener;
  function render(first = false) {
    const panel = location.pathname.split("/")[2] || "home";
    document.title = titles[panel] + " · Night Radio";
    root.dataset.panel = panel;
    for (const view of all("[data-view]"))
      view.hidden = !view.dataset.view.split(" ").includes(panel);
    $("#decor").hidden = panel !== "decor";
    $(".hotspots").inert = panel === "decor";
    if (panel === "home" || panel === "decor") {
      draft = { ...saved };
      kind = "lamp";
      samples();
    }
    if (panel === "computer") computer();
    const active = ["listen", "map"].includes(panel)
      ? "/Room/map"
      : panel === "focus"
        ? "/Room/focus"
        : "/Room";
    for (const a of document.querySelectorAll("#site-nav > a")) {
      if (a.pathname === active) a.setAttribute("aria-current", "page");
      else a.removeAttribute("aria-current");
    }
    document.body.classList.remove("nav-open");
    document.querySelector(".nr-menu").setAttribute("aria-expanded", "false");
    window.dispatchEvent(new CustomEvent("roomchange", { detail: panel }));
    if (!first) {
      window.scrollTo(0, 0);
      const focus =
        panel === "home" && opener?.getClientRects().length
          ? opener
          : panel === "computer" && location.search
            ? $("article:not([hidden]) a.key")
            : null;
      (focus || document.getElementById("content")).focus({
        preventScroll: true,
      });
    }
  }
  function navigate(url) {
    if (root.dataset.panel === "home") opener = document.activeElement;
    history.pushState(null, "", url);
    render();
  }
  document.addEventListener("click", (e) => {
    const a = e.target.closest("a[href]");
    if (
      !a ||
      e.defaultPrevented ||
      e.ctrlKey ||
      e.metaKey ||
      e.shiftKey ||
      e.altKey ||
      e.button ||
      a.origin !== location.origin ||
      !/^\/Room(?:\/|$)/.test(a.pathname)
    )
      return;
    e.preventDefault();
    navigate(a.href);
  });
  window.addEventListener("popstate", () => render());
  window.addEventListener(
    "keydown",
    (e) => {
      if (
        e.key !== "Escape" ||
        document.querySelector("dialog[open],:popover-open,details[open]") ||
        document.body.matches(".radio-open,.nav-open")
      )
        return;
      if (root.dataset.panel !== "home") {
        e.preventDefault();
        navigate(
          root.dataset.panel === "computer" && location.search
            ? "/Room/computer"
            : "/Room",
        );
      }
    },
    true,
  );
  window.roomUI = { root, $, all, read, save, tracks, navigate };
  render(true);
})();
