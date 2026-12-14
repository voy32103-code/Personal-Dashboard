(() => {
  const form = document.querySelector(".nr-editor-form");
  const get = (selector) => form.querySelector(selector);
  const tabs = [...form.querySelectorAll('[role="tab"]')];
  const pane = (tab) => document.getElementById(tab.getAttribute("aria-controls"));
  function select(current) {
    for (const tab of tabs) {
      tab.setAttribute("aria-selected", String(tab === current));
      tab.tabIndex = tab === current ? 0 : -1;
      pane(tab).hidden = tab !== current;
    }
  }
  tabs.forEach((tab, i) => {
    tab.onclick = () => select(tab);
    tab.onkeydown = (event) => {
      if (!["ArrowLeft", "ArrowRight", "Home", "End"].includes(event.key)) return;
      event.preventDefault();
      const next = { ArrowLeft: i - 1, ArrowRight: i + 1, Home: 0, End: -1 }[event.key];
      const target = tabs[(next + tabs.length) % tabs.length];
      select(target);
      target.focus();
    };
  });
  select(
    tabs.find((tab) =>
      pane(tab).querySelector(".field-validation-error,.input-validation-error"),
    ) || tabs[0],
  );
  let reporting = false;
  form.addEventListener(
    "invalid",
    (e) => {
      if (reporting) return;
      reporting = true;
      select(tabs.find((tab) => pane(tab).contains(e.target)) || tabs[0]);
      setTimeout(() => (reporting = false), 0);
    },
    true,
  );

  const lyrics = get("#lyrics-textarea");
  const title = get('[name="PortfolioItem.Title"]');
  const artist = get('[name="PortfolioItem.Artist"]');
  const message = get("#lyrics-feedback");
  const image = get("#image-preview");
  const cover = get(".studio-track img");
  const initial = [image.src, cover.src];
  let previewUrl;
  let revision = 0;
  function sync() {
    revision++;
    get(".studio-track strong").textContent = title.value;
    get(".studio-track p").textContent = artist.value;
    const lines = lyrics.value.split("\n").filter((line) => line.trim());
    get("#lyrics-count").textContent =
      lines.length + " dòng" + (isLrcFormat(lyrics.value) ? " LRC" : "");
    get("#lyrics-preview").textContent = lyrics.value.replace(/\[\d+:\d+(?:[.:]\d+)?\]/g, "");
  }
  for (const field of [lyrics, title, artist]) field.addEventListener("input", sync);
  sync();
  function preview(input, max) {
    const label = input.parentElement;
    const file = input.files[0];
    const error = file && file.size > max * 1024 * 1024 ? "Tệp vượt quá " + max + " MB." : "";
    input.setCustomValidity(error);
    const status = label.parentElement.querySelector("output");
    status.textContent = error || (file ? "Tệp vừa chọn · " + file.name : "");
    if (input.id !== "image-upload") return;
    if (previewUrl) URL.revokeObjectURL(previewUrl);
    previewUrl = file && !error ? URL.createObjectURL(file) : "";
    image.src = previewUrl || initial[0];
    cover.src = previewUrl || initial[1];
    const caption = label.parentElement.querySelector("small:first-child");
    if (caption) caption.textContent = previewUrl ? "Ảnh vừa chọn" : "Ảnh hiện tại";
  }
  for (const [input, max] of [
    [get("#image-upload"), 10],
    [get("#audio-upload"), Number(get("#audio-upload").dataset.limit)],
  ]) {
    input.parentElement.after(document.createElement("output"));
    input.onchange = () => preview(input, max);
    form.addEventListener("reset", () => setTimeout(() => preview(input, max), 0));
  }
  const audio = get("#audio-upload");
  const album = get('[name="PortfolioItem.Album"]');
  const description = get('[name="PortfolioItem.Description"]');
  const picture = get("#image-upload");
  const generated = new Map();
  let extracted;
  let selection = 0;
  audio.addEventListener("change", async () => {
    const token = ++selection;
    const file = audio.files[0];
    if (!file || !audio.validity.valid) return;
    const tags = await readMusicTags(file);
    if (token !== selection) return;
    for (const [field, value] of [[title,tags.title], [artist,tags.artist], [album,tags.album],
      [description,tags.album || tags.artist || tags.title]]) {
      if (field.value === "" || field.value === generated.get(field)) {
        field.value = value;
        generated.set(field, value);
      }
    }
    if (form.id === "create-project" && (!picture.files.length || picture.files[0] === extracted)) {
      const files = new DataTransfer();
      if (tags.cover) files.items.add(tags.cover);
      picture.files = files.files;
      extracted = picture.files[0];
      preview(picture, 10);
    }
    if (tags.note) audio.closest(".dropbox").querySelector("output").textContent += " · " + tags.note;
    sync();
  });
  form.onreset = () => {
    selection++;
    generated.clear();
    revision++;
    message.textContent = "";
    setTimeout(sync, 0);
  };
  async function importLyrics(load) {
    const version = ++revision;
    message.textContent = "Đang đọc lời…";
    try {
      const text = await load();
      if (version !== revision) return;
      if (!text?.trim()) {
        message.textContent = "Không tìm thấy lời. Bạn có thể nhập thủ công hoặc chọn tệp LRC.";
        return;
      }
      if (lyrics.value.trim() && !confirm("Thay phần lời đang sửa bằng nội dung mới?")) {
        message.textContent = "";
        return;
      }
      lyrics.value = text;
      sync();
      message.textContent = "Đã nhập lời. Kiểm tra trước khi lưu.";
    } catch {
      if (version === revision) message.textContent = "Không đọc được lời. Hãy thử lại.";
    } finally {
      if (
        version !== revision &&
        message.textContent === "Đang đọc lời…" &&
        !get("#btn-auto-lyrics").disabled
      )
        message.textContent = "";
    }
  }
  get("#lrc-file-upload").onchange = (e) => {
    const file = e.target.files[0];
    if (file) importLyrics(async () => cleanLRCContent(await file.text()));
    e.target.value = "";
  };
  get("#clear-lyrics").onclick = async () => {
    if (await window.nightConfirm("Xóa phần lời đang nhập?")) {
      lyrics.value = "";
      sync();
      message.textContent = "";
    }
  };
  get("#btn-auto-lyrics").onclick = async (e) => {
    if (!title.value.trim()) {
      select(tabs[0]);
      title.focus();
      title.reportValidity();
      return;
    }
    const btn = e.currentTarget;
    btn.disabled = true;
    const params = new URLSearchParams({ title: title.value.trim(), artist: artist.value.trim() });
    try {
      await importLyrics(async () => {
        const response = await fetch("/api/lyrics/search?" + params);
        if (response.status === 404) return "";
        if (!response.ok) throw Error();
        const data = await response.json();
        return data.success ? data.syncedLyrics || data.plainLyrics : "";
      });
    } finally {
      btn.disabled = false;
      if (message.textContent === "Đang đọc lời…") message.textContent = "";
    }
  };
})();
