(() => {
  "use strict";
  const form = document.querySelector("#music-import");
  const byId = id => document.getElementById(id);
  const list = byId("batch-list");
  const drop = form.querySelector(".intake");
  const start = byId("upload-batch");
  const retry = byId("retry-batch");
  const clear = byId("clear-batch");
  const note = byId("import-note");
  const defaultNote = note.textContent;
  const formats = byId("songs").accept.split(",");
  const max = +form.dataset.limit * 1024 * 1024;
  const items = [];
  const known = new Set();
  const titles = new Set();
  const key = (title, artist) => [title, artist].map(x =>
    (x || "").normalize("NFC").trim().toLowerCase()).join("\n");
  let busy = false;
  let ignored = 0;

  async function catalogue() {
    const response = await fetch("?handler=Catalogue", {cache: "no-store"});
    if (!response.ok || response.redirected) throw Error("Hãy đăng nhập lại để kiểm tra kho nhạc.");
    for (const row of await response.json()) {
      if (row.hash) known.add(row.hash);
      titles.add(key(row.title, row.artist));
    }
  }

  function setState(item, state, message) {
    item.state = state;
    item.row.dataset.state = state;
    item.status.textContent = message;
    item.progress.hidden = state !== "sending";
    item.again.hidden = !["error", "similar", "unreadable"].includes(state);
    item.again.textContent = state === "similar" ? "Vẫn nạp" : "Thử lại";
    for (const field of Object.values(item.fields)) {
      field.disabled = busy || !["ready", "error", "similar"].includes(state);
    }
  }

  function update() {
    const count = state => items.filter(item => item.state === state).length;
    const ready = count("ready");
    start.disabled = busy || !ready;
    start.textContent = busy ? "Đang xử lý…" : ready ? "Nạp " + ready + " bài" : "Nạp nhạc";
    retry.hidden = !count("error") && !count("unreadable");
    retry.disabled = busy;
    form.classList.toggle("has-tracks", items.length > 0);
    clear.hidden = !items.length && !ignored;
    clear.disabled = busy;
    for (const button of form.querySelectorAll("[data-pick], .discard, .again")) {
      if (button.disabled !== busy) button.disabled = busy;
    }
    const parts = [
      items.length ? count("done") + "/" + items.length + " đã nạp" : "Chưa chọn tệp",
      ready && ready + " sẵn sàng",
      count("duplicate") && count("duplicate") + " trùng",
      count("similar") && count("similar") + " cần kiểm tra",
      (count("error") + count("invalid") + count("unreadable")) &&
        (count("error") + count("invalid") + count("unreadable")) + " lỗi",
      ignored && ignored + " tệp khác đã bỏ qua"
    ];
    byId("batch-status").textContent = parts.filter(Boolean).join(" · ");
  }

  // Exact duplicates are blocked. Similar titles can be different recordings.
  function checkDuplicates() {
    const seen = new Set(known);
    const names = new Set(titles);
    for (const item of items) {
      if (!item.hash || ["done", "sending"].includes(item.state)) continue;
      const name = key(item.fields.title.value, item.fields.artist.value);
      if (seen.has(item.hash)) {
        setState(item, "duplicate", "Trùng tệp · bỏ qua");
        continue;
      }
      seen.add(item.hash);
      if (item.state === "error") {
        for (const field of Object.values(item.fields)) field.disabled = false;
        continue;
      }
      if (names.has(name) && item.approved !== name) {
        setState(item, "similar", "Cùng tên và nghệ sĩ");
      } else {
        setState(item, "ready", item.note || "Sẵn sàng");
      }
      names.add(name);
    }
  }

  function remove(item) {
    if (item.url) URL.revokeObjectURL(item.url);
    item.row.remove();
    items.splice(items.indexOf(item), 1);
  }

  function add(file, path) {
    const row = byId("import-row").content.firstElementChild.cloneNode(true);
    const fields = Object.fromEntries([...row.querySelectorAll("input")].map(el => [el.dataset.field, el]));
    const item = {file, row, fields, status:row.querySelector(".file-status"),
      progress:row.querySelector("progress"), again:row.querySelector(".again")};
    row.querySelector(".file-name").textContent = path + " · " + (file.size / 1048576).toFixed(2) + " MB";
    row.querySelector(".discard").onclick = () => {
      remove(item);
      checkDuplicates();
      update();
    };
    row.onchange = () => {
      if (!busy) { checkDuplicates(); update(); }
    };
    item.again.onclick = () => {
      if (item.state === "similar") {
        item.approved = key(fields.title.value, fields.artist.value);
        checkDuplicates();
        update();
      } else if (item.state === "unreadable") {
        run(() => prepare(item));
      } else {
        run(() => upload(item));
      }
    };
    setState(item, "waiting", "Đang chờ đọc");
    list.append(row);
    items.push(item);
    return item;
  }

  async function prepare(item) {
    const {file, fields} = item;
    if (!file.size || file.size > max) {
      setState(item, "invalid", file.size ? "Vượt quá " + form.dataset.limit + " MB" : "Tệp trống");
      return;
    }
    setState(item, "reading", "Đang đọc thẻ nhạc…");
    try {
      // Read one file at a time, even when an entire directory was selected.
      const tags = await readMusicTags(file);
      const digest = await crypto.subtle.digest("SHA-256", await file.arrayBuffer());
      item.hash = Array.from(new Uint8Array(digest), b => b.toString(16).padStart(2,"0")).join("").toUpperCase();
      for (const field of Object.keys(fields)) fields[field].value = tags[field];
      item.note = tags.note;
      if (tags.cover) {
        item.cover = tags.cover;
        item.url = URL.createObjectURL(tags.cover);
        item.row.querySelector("img").src = item.url;
      }
      setState(item, "ready", item.note || "Sẵn sàng");
    } catch {
      setState(item, "unreadable", "Không đọc được tệp. Hãy kiểm tra quyền truy cập.");
    }
  }

  function send(item, data) {
    return new Promise((resolve, reject) => {
      const xhr = new XMLHttpRequest();
      xhr.open("POST", form.action);
      xhr.timeout = 600000;
      xhr.responseType = "json";
      xhr.upload.onprogress = e => {
        if (!e.lengthComputable) return;
        const value = Math.floor(100 * e.loaded / e.total);
        item.progress.value = value;
        item.status.textContent = value < 100 ? "Đang gửi " + value + "%" : "Đang lưu lên kho nhạc…";
      };
      xhr.onload = () => {
        if (xhr.status === 409) return resolve({duplicate:true});
        if (xhr.status === 200 && xhr.response?.id) return resolve(xhr.response);
        const hint = xhr.status === 413 ? "Máy chủ từ chối dung lượng tệp." :
          xhr.status === 401 || xhr.status === 403 || xhr.responseURL.includes("/Login")
            ? "Phiên làm việc đã hết. Hãy đăng nhập lại." : "Không thể lưu bài hát. Hãy thử lại.";
        reject(Error(xhr.response?.error || hint));
      };
      xhr.onerror = xhr.ontimeout = xhr.onabort = () => reject(Error("Kết nối bị gián đoạn. Hãy thử lại."));
      xhr.send(data);
    });
  }

  async function upload(item) {
    if (!item.fields.title.value.trim()) {
      setState(item, "error", "Hãy nhập tên bài hát.");
      return;
    }
    const data = new FormData();
    data.append("__RequestVerificationToken", form.elements.__RequestVerificationToken.value);
    data.append("audio", item.file, item.file.name);
    if (item.cover) data.append("cover", item.cover);
    for (const [name, input] of Object.entries(item.fields)) data.append(name, input.value.trim());
    item.row.scrollIntoView({block: "nearest", behavior: "instant"});
    item.progress.value = 0;
    setState(item, "sending", "Đang gửi…");
    try {
      const result = await send(item, data);
      known.add(result.hash || item.hash);
      if (result.duplicate) {
        setState(item, "duplicate", "Đã có trong kho nhạc");
        return;
      }
      titles.add(key(item.fields.title.value, item.fields.artist.value));
      const link = item.row.querySelector(".view-track");
      link.href = "/Portfolio/Details/" + result.id;
      link.hidden = false;
      setState(item, "done", "Đã nạp ✓");
    } catch (error) {
      setState(item, "error", error.message);
    }
  }

  async function run(action) {
    if (busy) return;
    note.textContent = defaultNote;
    busy = true;
    for (const field of list.querySelectorAll("input")) field.disabled = true;
    update();
    try {
      await action();
    } catch (error) {
      note.textContent = error.message || "Không đọc được thư mục. Hãy dùng nút Chọn thư mục.";
    } finally {
      busy = false;
      checkDuplicates();
      update();
    }
  }

  async function select(files) {
    await catalogue();
    const added = [];
    let read = 0;
    for (const {file, path} of files) {
      if (!formats.some(ext => file.name.toLowerCase().endsWith(ext))) { ignored++; continue; }
      added.push(add(file, path));
    }
    update();
    if (added.length) {
      form.querySelector(".batch-head").scrollIntoView({block:"start", behavior:"instant"});
    }
    for (const item of added) {
      await prepare(item);
      if (added.length > 8) byId("batch-status").textContent = "Đã đọc " + (++read) + "/" + added.length + " tệp";
    }
  }

  async function visit(entry, files) {
    if (entry.isFile) {
      const file = await new Promise((ok, fail) => entry.file(ok, fail));
      files.push({file, path:entry.fullPath.replace(/^\//, "")});
    } else if (entry.isDirectory) {
      const reader = entry.createReader();
      for (;;) {
        const entries = await new Promise((ok, fail) => reader.readEntries(ok, fail));
        if (!entries.length) break;
        for (const child of entries) await visit(child, files);
      }
    }
  }

  for (const button of form.querySelectorAll("[data-pick]")) {
    const input = byId(button.dataset.pick);
    button.onclick = () => input.click();
    input.onchange = () => {
      const files = [...input.files].map(file => ({file, path:file.webkitRelativePath || file.name}));
      input.value = "";
      if (files.length) run(() => select(files));
    };
  }
  drop.ondragover = e => { e.preventDefault(); drop.classList.toggle("over", !busy); };
  drop.ondragleave = () => drop.classList.remove("over");
  drop.ondrop = e => {
    e.preventDefault();
    drop.classList.remove("over");
    if (busy) return;
    // Browser drag handles are only available synchronously in the drop event.
    const entries = [...e.dataTransfer.items].map(i => i.webkitGetAsEntry?.()).filter(Boolean);
    const files = [...e.dataTransfer.files].map(file => ({file, path:file.name}));
    run(async () => {
      if (!entries.length) return select(files);
      const found = [];
      for (const entry of entries) await visit(entry, found);
      await select(found);
    });
  };
  function sendBatch(states) {
    run(async () => {
      for (const item of items.filter(i => states.includes(i.state))) {
        if (item.state === "unreadable") {
          await prepare(item);
          checkDuplicates();
        }
        if (item.state === "ready" || item.state === "error") await upload(item);
        update();
      }
    });
  }
  form.onsubmit = e => {
    e.preventDefault();
    if (busy) return;
    checkDuplicates();
    sendBatch(["ready"]);
  };
  retry.onclick = () => sendBatch(["error", "unreadable"]);
  clear.onclick = () => {
    for (const item of [...items]) remove(item);
    ignored = 0;
    update();
  };
  window.addEventListener("beforeunload", event => {
    if (busy || items.some(i => ["ready","error"].includes(i.state))) {
      event.preventDefault();
      event.returnValue = true;
    }
  });
})();
