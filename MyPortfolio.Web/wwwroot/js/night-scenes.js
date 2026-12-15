/* Decorative scenes share preferences, but never change the player or its queue. */
(() => {
  const hosts = [...document.querySelectorAll("[data-night-scene]")];
  if (!hosts.length) return;

  const scenes = Object.freeze({
    rain: {
      name: "Mưa tím",
      description: "Cửa sổ mưa, đèn bên trang sách và mèo cam ngủ trên ghế",
    },
    citypop: {
      name: "Night City Pop",
      description: "Mặt trời hồng bên hàng cọ, tàu điện băng qua phố xanh neon",
    },
    shanghai: {
      name: "Thượng Hải",
      description:
        "Đèn lồng bên cửa sổ, tháp Đông Phương Minh Châu và thuyền trên sông Hoàng Phố",
    },
    sunset: {
      name: "Hoàng hôn",
      description: "Mây trôi trên dãy núi, nắng chiều phủ màu đào lên mặt hồ",
    },
    moon: {
      name: "Vườn trăng",
      description: "Trăng trên núi, ánh sao và mặt hồ xanh ngọc lấp lánh",
    },
  });
  const storageKey = "nightRadio.scene.v1";
  const motionKey = "nightRadio.sceneMotion.v1";
  const reduced = window.matchMedia("(prefers-reduced-motion: reduce)");
  const cache = new Map();
  let revision = 0;
  let current = "rain";
  let animate = true;

  try {
    const saved = localStorage.getItem(storageKey);
    if (Object.hasOwn(scenes, saved)) current = saved;
    animate = localStorage.getItem(motionKey) !== "off";
  } catch {
    /* The artwork also works without browser storage. */
  }

  function save(key, value) {
    try {
      localStorage.setItem(key, value);
    } catch {
      /* Keep this tab's choice. */
    }
  }

  // The nickname is display-only. Never include it in a request or in HTML.
  const greeting = document.querySelector("#nr-greeting");
  const nicknameKey = "nightRadio.nickname.v1";
  const nickname = greeting?.querySelector("input");
  function showGuest(value) {
    document.querySelectorAll("[data-guest]").forEach((el) => {
      el.textContent = value || "bạn";
      el.classList.toggle("nr-long-name", value.length > 8);
    });
  }
  if (greeting && nickname) {
    try {
      nickname.value = (localStorage.getItem(nicknameKey) || "").slice(0, 16);
      showGuest(nickname.value);
    } catch {
      /* Optional preference. */
    }
    greeting.addEventListener("submit", (event) => {
      event.preventDefault();
      const value = nickname.value.trim();
      nickname.value = value;
      showGuest(value);
      const status = greeting.querySelector("small");
      try {
        if (value) localStorage.setItem(nicknameKey, value);
        else localStorage.removeItem(nicknameKey);
        status.textContent = value
          ? "Đã lưu lời chào ở trang chủ. Để trống để xóa."
          : "Đã xóa biệt danh trên trình duyệt này.";
      } catch {
        status.textContent = "Trình duyệt chặn lưu. Lời chào chỉ áp dụng ở trang này.";
      }
    });
  }

  function applyTheme(id) {
    const root = document.documentElement;
    root.dataset.theme = id;
    const meta = document.querySelector('meta[name="theme-color"]');
    if (meta) meta.content = getComputedStyle(root).getPropertyValue("--nr-bg").trim();
    document.querySelectorAll("[data-theme-title]").forEach((el) => {
      el.textContent = scenes[id].name;
    });
  }

  // Clip only the glass. Keep the original mullions, flowers, desk and sleeping cat.
  function paint(canvas, source, index, transition) {
    const ns = "http://www.w3.org/2000/svg";
    const create = (tag, attrs) => {
      const node = document.createElementNS(ns, tag);
      for (const [key, value] of Object.entries(attrs)) node.setAttribute(key, value);
      return node;
    };
    const overlay = create("svg", {
      viewBox: "0 0 941 874",
      "aria-hidden": "true",
      focusable: "false",
    });
    const clip = create("clipPath", { id: "glass-" + index });
    clip.append(
      create("path", {
        d: "M314 45h139v188H314z M467 45h126v188H467z M618 45h131v188H618z M763 45h136v188H763z M314 250h139v116l-26 4-30-10-19 18-41 13-23 35z M467 250h126v179l-53 3-40-49-33-20z M618 250h131v157l-26 23H618z M763 250h136v67l-35-6-24 15-53 15-24 56z",
      }),
    );
    const glass = create("g", { "clip-path": "url(#" + clip.id + ")" });
    if (source) {
      const scene = clone(source, index);
      scene.setAttribute("viewBox", "107 15 177 128");
      scene.setAttribute("x", "310");
      scene.setAttribute("y", "39");
      scene.setAttribute("width", "594");
      scene.setAttribute("height", "400");
      scene.setAttribute("opacity", ".73");
      glass.append(scene);
    } else {
      const rain = create("g", {
        class: "scene-rain",
        stroke: "#ceeeff",
        "stroke-width": 2,
        opacity: ".36",
      });
      for (let i = 0; i < 64; i++) {
        const x = 315 + ((i * 157) % 597),
          y = ((i * 71) % 454) - 48;
        rain.append(create("path", { d: "M" + x + " " + y + "l-4 18" }));
      }
      glass.append(rain);
    }
    // A01 is a wider landscape with the window on the right.
    if (canvas.closest(".nr-hero-art")) {
      overlay.setAttribute("viewBox", "0 0 1774 887");
      overlay.setAttribute("preserveAspectRatio", "xMaxYMid slice");
      glass.setAttribute("transform", "translate(520,-42) scale(1.29,1.03)");
    }
    overlay.append(clip, glass);
    canvas.querySelector(":scope > svg")?.remove();
    canvas.prepend(overlay);
    if (transition && animate && !reduced.matches)
      overlay.animate([{ opacity: 0 }, { opacity: 1 }], { duration: 420, easing: "ease-out" });
  }

  function updateMotion() {
    document.documentElement.dataset.sceneMotion = animate && !reduced.matches ? "on" : "off";
    window.dispatchEvent(new CustomEvent("night-motion", { detail: { animate } }));
    hosts.forEach((host) => {
      host.classList.toggle("scene-still", !animate || reduced.matches || document.hidden);
      const button = host.querySelector("[data-scene-motion]");
      const playing = animate && !reduced.matches;
      button.disabled = reduced.matches;
      button.setAttribute("aria-pressed", String(playing));
      const label = reduced.matches
        ? "Đang giảm chuyển động theo cài đặt hệ thống"
        : playing
          ? "Tạm dừng chuyển động cảnh"
          : "Bật chuyển động cảnh";
      button.setAttribute("aria-label", label);
      button.title = label;
      button.textContent = host.dataset.nightScene === "menu" ? label : "";
    });
  }

  function load(id) {
    if (!cache.has(id)) {
      cache.set(
        id,
        fetch("/night-radio/scenes/" + id + ".svg")
          .then((response) => {
            if (!response.ok) throw Error("Scene unavailable");
            return response.text();
          })
          .then((text) => {
            const document = new DOMParser().parseFromString(text, "image/svg+xml");
            if (
              document.querySelector("parsererror") ||
              document.documentElement.localName !== "svg"
            )
              throw Error("Invalid scene");
            return document.documentElement;
          })
          .catch((error) => {
            cache.delete(id);
            throw error;
          }),
      );
    }
    return cache.get(id);
  }

  function clone(source, index) {
    const svg = document.importNode(source, true);
    const prefix = "nr-scene-" + index + "-";
    svg.querySelectorAll("[id]").forEach((element) => {
      element.id = prefix + element.id;
    });
    svg.querySelectorAll("*").forEach((element) => {
      [...element.attributes].forEach((attribute) => {
        if (attribute.value.includes("url(#"))
          element.setAttribute(
            attribute.name,
            attribute.value.replace(/url\(#([^)]+)\)/g, (_, id) => "url(#" + prefix + id + ")"),
          );
      });
    });
    svg.setAttribute("aria-hidden", "true");
    svg.setAttribute("focusable", "false");
    return svg;
  }

  async function select(id, persist = true) {
    if (!Object.hasOwn(scenes, id)) return;
    const request = ++revision;
    hosts.forEach((host) =>
      host.querySelector(".nr-scene-canvas")?.setAttribute("aria-busy", "true"),
    );
    try {
      const source = id === "rain" ? null : await load(id);
      if (request !== revision) return;
      applyTheme(id);
      hosts.forEach((host, index) => {
        const canvas = host.querySelector(".nr-scene-canvas");
        if (canvas) {
          paint(canvas, source, index, persist && host.dataset.scene !== id);
          canvas.setAttribute("aria-label", scenes[id].description);
        }
        host.querySelector(".nr-scene-status").classList.add("visually-hidden");
        host.dataset.scene = id;
        host
          .querySelectorAll("[data-scene-choice]")
          .forEach((button) =>
            button.setAttribute("aria-pressed", String(button.dataset.sceneChoice === id)),
          );
        host.querySelector(".nr-scene-status").textContent = "Khung cảnh · " + scenes[id].name;
      });
      if (persist) save(storageKey, id);
    } catch {
      if (request === revision)
        hosts.forEach((host) => {
          host.querySelector(".nr-scene-status").classList.remove("visually-hidden");
          host.querySelector(".nr-scene-status").textContent =
            "Chưa tải được cảnh. Bấm chọn lại để thử.";
        });
    } finally {
      if (request === revision) {
        hosts.forEach((host) => {
          host.querySelector(".nr-scene-canvas")?.removeAttribute("aria-busy");
          host.querySelectorAll("[data-scene-choice]").forEach((button) => {
            button.disabled = false;
          });
        });
        updateMotion();
      }
    }
  }

  hosts.forEach((host) => {
    host
      .querySelectorAll("[data-scene-choice]")
      .forEach((button) =>
        button.addEventListener("click", () => select(button.dataset.sceneChoice)),
      );
    host.querySelector("[data-scene-motion]").addEventListener("click", () => {
      animate = !animate;
      save(motionKey, animate ? "on" : "off");
      updateMotion();
    });
  });
  const observer = new IntersectionObserver(
    (entries) => {
      entries.forEach((entry) =>
        entry.target
          .closest("[data-night-scene]")
          .classList.toggle("scene-offscreen", !entry.isIntersecting),
      );
    },
    { threshold: 0.01 },
  );
  // On small screens the figure uses display: contents and has no box of its own.
  document.querySelectorAll(".nr-scene-canvas").forEach((canvas) => observer.observe(canvas));
  reduced.addEventListener("change", updateMotion);
  document.addEventListener("visibilitychange", updateMotion);
  updateMotion();
  select(current, false);
})();
