/* Enhancements use the single player and SignalR connection owned by _Layout. */
(() => {
  window.nightConfirm = (message) =>
    new Promise((resolve) => {
      const modal = document.createElement("dialog");
      const title = document.createElement("h2");
      title.textContent = message;
      const actions = document.createElement("div");
      actions.className = "d-flex gap-3";
      const cancel = document.createElement("button");
      cancel.type = "button";
      cancel.className = "btn btn-secondary";
      cancel.textContent = "Giữ lại";
      const confirm = document.createElement("button");
      confirm.type = "button";
      confirm.className = "btn btn-danger";
      confirm.textContent = "Xác nhận xóa";
      actions.append(cancel, confirm);
      modal.append(title, actions);
      document.body.append(modal);
      cancel.onclick = () => modal.close("cancel");
      confirm.onclick = () => modal.close("confirm");
      modal.onclose = () => {
        resolve(modal.returnValue === "confirm");
        modal.remove();
      };
      modal.showModal();
      cancel.focus();
    });
  const menu = document.querySelector(".nr-menu");
  menu?.addEventListener("click", () => {
    const open = document.body.classList.toggle("nav-open");
    menu.setAttribute("aria-expanded", String(open));
  });
  let radioTrigger;
  const deck = document.querySelector(".player-bar");
  function closeRadio() {
    document.body.classList.remove("radio-open");
    deck.dispatchEvent(new Event("nrx-close"));
    fitTrack();
    deck.removeAttribute("role");
    deck.removeAttribute("aria-modal");
    document
      .querySelectorAll("[data-open-radio]")
      .forEach((b) => b.setAttribute("aria-expanded", "false"));
    radioTrigger?.focus({ preventScroll: true });
    search.value = "";
    filterQueue();
  }
  document.querySelectorAll("[data-open-radio]").forEach((button) =>
    button.addEventListener("click", () => {
      radioTrigger = button;
      document.body.classList.add("radio-open");
      deck.setAttribute("role", "dialog");
      deck.setAttribute("aria-modal", "true");
      document
        .querySelectorAll("[data-open-radio]")
        .forEach((b) => b.setAttribute("aria-expanded", "true"));
      document.querySelector("[data-collapse]").addEventListener("click", () => {
        if (deck.classList.contains("nrx-tray")) deck.querySelector(".nrx-more").click();
        else closeRadio();
      });
      document.querySelector("[data-close-radio]").focus();
      renderQueue();
    }),
  );
  document.querySelector("[data-close-radio]")?.addEventListener("click", closeRadio);
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape") {
      if (document.querySelector("dialog[open]")) return;
      if (document.body.classList.contains("radio-open")) closeRadio();
      else {
        document.body.classList.remove("nav-open");
        document.querySelector(".nr-account")?.removeAttribute("open");
        menu?.setAttribute("aria-expanded", "false");
      }
    }
    if (
      event.key === "Tab" &&
      document.body.classList.contains("radio-open") &&
      !document.querySelector("dialog[open]")
    ) {
      const nodes = [...deck.querySelectorAll("button,a[href],input")].filter(
        (el) => el.getClientRects().length && !el.hidden && !el.disabled,
      );
      if (event.shiftKey && document.activeElement === nodes[0]) {
        nodes.at(-1).focus();
        event.preventDefault();
      }
      if (!event.shiftKey && document.activeElement === nodes.at(-1)) {
        nodes[0].focus();
        event.preventDefault();
      }
    }
  });
  document.querySelectorAll("[data-toggle-password]").forEach((button) =>
    button.addEventListener("click", () => {
      const input = document.getElementById(button.dataset.togglePassword);
      const show = input.type === "password";
      input.type = show ? "text" : "password";
      button.textContent = show ? "Ẩn" : "Hiện";
      button.setAttribute("aria-pressed", String(show));
    }),
  );
  function fallback(img) {
    if (!(img instanceof HTMLImageElement) || img.matches(".nr-cv img")) return;
    const path =
      img.dataset.fallback ||
      (img.matches(".nr-portrait") ? "/img/myimg.jpg" : "/night-radio/art/ke-bang.png");
    if (img.getAttribute("src") !== path) img.src = path;
  }
  document.addEventListener("error", (e) => fallback(e.target), true);
  document.querySelectorAll("img[src]").forEach((img) => {
    if (img.complete && !img.naturalWidth) fallback(img);
  });
  document.querySelector("[data-back]")?.addEventListener("click", (e) => {
    if (document.referrer.startsWith(location.origin)) {
      e.preventDefault();
      history.back();
    }
  });
  const range = document.getElementById("nr-seek");
  function paintSeek() {
    range.style.setProperty("--nrx-position", range.value + "%");
  }
  range?.addEventListener("input", () => {
    paintSeek();
    if (Number.isFinite(audio.duration) && audio.duration > 0) {
      audio.currentTime = (audio.duration * Number(range.value)) / 100;
      window.sendSignalRSeek(audio.currentTime);
    }
  });
  audio.addEventListener("timeupdate", () => {
    if (Number.isFinite(audio.duration) && audio.duration > 0) {
      range.value = (audio.currentTime / audio.duration) * 100;
      paintSeek();
    }
  });
  audio.addEventListener("play", () => {
    document.querySelectorAll("video").forEach((v) => v.pause());
  });
  audio.addEventListener("error", () => {
    updatePlayIcon(false);
    window.showToast(
      "Chưa tải được bài nhạc. Kiểm tra kết nối rồi bấm Play để thử lại.",
      "warning",
    );
  });
  document.addEventListener(
    "play",
    (event) => {
      if (!(event.target instanceof HTMLMediaElement)) return;
      document.querySelectorAll("audio,video").forEach((media) => {
        if (media !== event.target) media.pause();
      });
      if (event.target !== audio) updatePlayIcon(false);
    },
    true,
  );
  document.querySelectorAll(".nr-editor label:not([for])").forEach((label) => {
    const field = label.parentElement.querySelector("input[id],textarea[id]");
    if (field) label.htmlFor = field.id;
  });
  document.addEventListener("visibilitychange", () =>
    document.body.classList.toggle("motion-paused", document.hidden),
  );
  function fitTrack() {
    for (const field of deck.querySelectorAll("#current-title, #current-desc")) {
      const text = field.textContent;
      field.title = text;
      field.classList.remove("nrx-long", "nrx-scroll");
      field.textContent = text;
      if (!document.body.classList.contains("radio-open")) continue;
      field.classList.toggle("nrx-long", field.scrollWidth > field.clientWidth + 1);
      if (field.scrollWidth <= field.clientWidth + 1) continue;
      const label = document.createElement("span");
      label.textContent = text;
      field.classList.add("nrx-scroll");
      field.replaceChildren(label);
      const travel = Math.max(0, label.offsetWidth - field.clientWidth);
      field.style.setProperty("--nrx-distance", -travel + "px");
      field.style.setProperty("--nrx-speed", Math.max(6, travel / 22) + "s");
    }
  }
  // Resize and font changes affect the number of glyphs fitting in the real LCD.
  const metadata = document.getElementById("song-info");
  new ResizeObserver(fitTrack).observe(metadata);
  document.fonts.ready.then(fitTrack);
  const search = document.getElementById("queue-filter");
  function filterQueue() {
    const term = search.value.trim().toLocaleLowerCase("vi");
    const items = [...document.querySelectorAll("#nr-queue-list li")];
    for (const item of items)
      item.hidden = !item.textContent.toLocaleLowerCase("vi").includes(term);
    document.getElementById("queue-none").hidden =
      !items.length || items.some((item) => !item.hidden);
  }
  search.addEventListener("input", filterQueue);
  function renderQueue() {
    const target = document.getElementById("nr-queue-list");
    const focusIndex = [...target.querySelectorAll("button")].indexOf(document.activeElement);
    const previousScroll = target.scrollTop;
    target.replaceChildren();
    document.getElementById("nr-queue-empty").hidden = playlist.length > 0;
    playlist.forEach((song, i) => {
      const li = document.createElement("li");
      const button = document.createElement("button");
      button.type = "button";
      const cover = document.createElement("img");
      cover.alt = "";
      cover.loading = "lazy";
      cover.src = song.imageUrl || "/night-radio/art/ke-bang.png";
      const label = document.createElement("span");
      const artist = document.createElement("small");
      label.textContent = song.title;
      artist.textContent = song.artist || "";
      label.append(artist);
      button.append(cover, label);
      if (i === currentIndex) button.setAttribute("aria-current", "true");
      button.addEventListener("click", () => playOrToggle(song, playlist));
      li.append(button);
      target.append(li);
    });
    const song = playlist[currentIndex];
    filterQueue();
    target.scrollTop = previousScroll;
    if (focusIndex >= 0)
      target.querySelectorAll("button")[focusIndex]?.focus({ preventScroll: true });
    const link = document.getElementById("nr-track-link");
    link.hidden = !song?.id;
    if (song?.id) link.href = "/Portfolio/Details/" + song.id;
    const heart = document.getElementById("nr-heart");
    const known = !!song?.id && typeof song.isFavorite === "boolean";
    heart.hidden = !known;
    if (!known) {
      delete heart.dataset.nrxFavorite;
    } else {
      heart.dataset.nrxFavorite = String(song.isFavorite);
      if (heart.matches("button")) {
        heart.setAttribute("aria-pressed", String(song.isFavorite));
        heart.setAttribute("aria-label", "Yêu thích " + song.title);
      } else {
        heart.setAttribute(
          "aria-label",
          song.isFavorite ? "Chủ trang yêu thích" : "Chưa nằm trong kệ yêu thích",
        );
      }
    }
    const now = document.getElementById("nrx-now");
    now.textContent = song ? [song.title, song.artist].filter(Boolean).join(" · ") : "";
    fitTrack();
    now.hidden = !song || !document.querySelector("#song-info .nrx-scroll");
  }
  window.addEventListener("favoriteChanged", ({ detail }) => {
    const song = playlist.find((item) => item.id === detail.id);
    if (song) song.isFavorite = detail.isFavorite;
    renderQueue();
  });
  window.addEventListener("nrx-track", renderQueue);
  window.addEventListener("songLoaded", renderQueue);
  window.addEventListener("playerPlayStateChange", () => {
    renderQueue();
    document.getElementById("shuffle-btn").setAttribute("aria-pressed", String(isShuffle));
    document.getElementById("repeat-btn").setAttribute("aria-pressed", String(isRepeat));
  });
  document.querySelector("button#nr-heart")?.addEventListener("click", async (event) => {
    const button = event.currentTarget,
      song = playlist[currentIndex];
    if (!song) return;
    button.disabled = true;
    try {
      const response = await fetch("/?handler=ToggleHeart&id=" + song.id, {
        method: "POST",
        headers: {
          RequestVerificationToken: getAntiforgeryToken(),
          "X-Requested-With": "XMLHttpRequest",
        },
      });
      const data = await response.json();
      if (!response.ok || !data.success) throw Error();
      song.isFavorite = data.isFavorite;
      const card = document.querySelector('.js-play-card[data-id="' + song.id + '"] .nr-favorite');
      if (card) {
        card.setAttribute("aria-pressed", String(data.isFavorite));
        card.querySelector("i").className = data.isFavorite ? "fas fa-heart" : "far fa-heart";
      }
      window.dispatchEvent(
        new CustomEvent("favoriteChanged", {
          detail: { id: song.id, isFavorite: data.isFavorite },
        }),
      );
    } catch {
      window.showToast("Chưa lưu được yêu thích. Hãy thử lại.", "warning");
    } finally {
      button.disabled = false;
    }
  });
  document
    .getElementById("mini-video-dock")
    .addEventListener("close", () => document.getElementById("mini-video-body").replaceChildren());
  // Follow lyrics only until the reader chooses to scroll independently.
  const lyrics = document.querySelector(".nr-lyrics");
  const follow = document.getElementById("nr-follow");
  if (lyrics && follow) {
    lyrics.addEventListener(
      "wheel",
      () => {
        lyrics.dataset.manual = "true";
        follow.hidden = false;
      },
      { passive: true },
    );
    lyrics.addEventListener(
      "touchstart",
      () => {
        lyrics.dataset.manual = "true";
        follow.hidden = false;
      },
      { passive: true },
    );
    follow.addEventListener("click", () => {
      delete lyrics.dataset.manual;
      follow.hidden = true;
      document.querySelector(".lyrics-line.active")?.scrollIntoView({ block: "nearest" });
    });
  }
})();
window.renderNightVideo = (target, song) => {
  target.replaceChildren();
  const yt = getYouTubeEmbedUrl(song.videoUrl);
  let source;
  try {
    source = new URL(yt || song.videoUrl, location.origin);
  } catch {
    return;
  }
  if (!["http:", "https:"].includes(source.protocol)) return;
  const media = document.createElement(yt ? "iframe" : "video");
  media.src = source.href;
  media.title = song.title || "Video";
  media.controls = true;
  media.autoplay = true;
  media.setAttribute("allowfullscreen", "");
  media.setAttribute("allow", "autoplay; encrypted-media");
  media.addEventListener("error", () =>
    window.showToast("Chưa tải được video. Hãy kiểm tra kết nối và thử lại.", "warning"),
  );
  target.append(media);
};
audio.addEventListener("play", () => {
  document.getElementById("mini-video-dock").close();
  const section = document.getElementById("video-section");
  if (section) {
    section.hidden = true;
    document.getElementById("video-player-target").replaceChildren();
    const text = document.getElementById("video-btn-text");
    if (text) text.textContent = "Xem video";
  }
});
