(() => {
  const { root, $, all, read, save } = window.roomUI;
  const duration = 25 * 60 * 1000;
  const previous = read("timer", {});
  const timer = {
    ms:
      Number.isFinite(previous.ms) &&
      previous.ms >= 0 &&
      previous.ms <= duration
        ? previous.ms
        : duration,
    end:
      Number.isSafeInteger(previous.end) && previous.end > 0 ? previous.end : 0,
    sessions:
      Number.isSafeInteger(previous.sessions) && previous.sessions >= 0
        ? previous.sessions
        : 0,
  };
  function tick() {
    if (timer.end) {
      timer.ms = Math.max(0, Math.min(duration, timer.end - Date.now()));
      if (!timer.ms) {
        timer.end = 0;
        timer.sessions++;
        save("timer", timer);
        showToast("Đã hoàn thành một phiên tập trung. Nghỉ chút nhé!");
      }
    }
    root.toggleAttribute("data-focusing", Boolean(timer.end));
    const seconds = Math.ceil(timer.ms / 1000);
    $("#remaining").textContent = [Math.floor(seconds / 60), seconds % 60]
      .map((n) => String(n).padStart(2, "0"))
      .join(":");
    $("#phase").textContent = timer.ms ? "TẬP TRUNG" : "HOÀN THÀNH";
    $("#run-timer").textContent = timer.end
      ? "Ⅱ  Tạm dừng"
      : !timer.ms
        ? "Phiên mới"
        : timer.ms === duration
          ? "Bắt đầu"
          : "Tiếp tục";
    const count = "Đã xong " + timer.sessions + " phiên";
    if ($("#sessions").textContent !== count)
      $("#sessions").textContent = count;
  }
  $("#run-timer").onclick = () => {
    if (timer.end) {
      tick();
      timer.end = 0;
    } else {
      timer.ms ||= duration;
      timer.end = Date.now() + timer.ms;
    }
    save("timer", timer);
    tick();
  };
  $("#reset-timer").onclick = () => {
    timer.end = 0;
    timer.ms = duration;
    save("timer", timer);
    tick();
  };
  tick();
  setInterval(() => {
    if (timer.end && !document.hidden) tick();
  }, 500);
  document.addEventListener("visibilitychange", tick);

  const data = read("tasks", []);
  const tasks = Array.isArray(data)
    ? data.filter((t) => typeof t?.title === "string")
    : [];
  function renderTasks() {
    $("#tasks").replaceChildren(
      ...tasks.map((task, i) => {
        const li = document.createElement("li"),
          label = document.createElement("label");
        const toggle = document.createElement("input"),
          remove = document.createElement("button");
        toggle.type = "checkbox";
        toggle.checked = !!task.done;
        toggle.onchange = () => {
          task.done = toggle.checked;
          save("tasks", tasks);
        };
        label.append(toggle, document.createTextNode(task.title));
        remove.textContent = "×";
        remove.setAttribute("aria-label", "Xóa việc " + (i + 1));
        remove.onclick = () => {
          tasks.splice(i, 1);
          save("tasks", tasks);
          renderTasks();
          (all("#tasks button")[i] || $("#new-task input")).focus();
        };
        li.append(label, remove);
        return li;
      }),
    );
  }
  $("#new-task").onsubmit = (e) => {
    e.preventDefault();
    const field = $("#new-task input"),
      title = field.value.trim();
    if (!title) return;
    tasks.push({ title, done: false });
    save("tasks", tasks);
    field.value = "";
    renderTasks();
    $("#tasks").scrollTop = $("#tasks").scrollHeight;
    field.focus();
  };
  renderTasks();

  // One looping noise buffer per active effect, separate from the music element.
  let context;
  const channels = new Map();
  function channel(key) {
    const rate = context.sampleRate;
    const buffer = context.createBuffer(1, rate * 10, rate),
      wave = buffer.getChannelData(0);
    let low = 0;
    for (let i = 0; i < wave.length; i++) {
      const noise = Math.random() * 2 - 1;
      low = 0.92 * low + 0.08 * noise;
      wave[i] =
        key === "rain" ? 0.22 * noise + 0.52 * low : key === "fire" ? low : 0;
    }
    for (let i = 0; i < wave.length; ) {
      const typing = key === "keyboard";
      const length = rate * (typing ? 0.048 : 0.016),
        frequency = typing ? 260 + Math.random() * 180 : 100;
      for (let j = 0; j < length && i + j < wave.length; j++) {
        wave[i + j] +=
          Math.exp((-6 * j) / length) *
          (0.35 * Math.sin((2 * Math.PI * j * frequency) / rate) +
            Math.random() -
            0.5) *
          (key === "rain" ? 0.16 : 1);
      }
      i += Math.ceil(
        rate *
          (typing
            ? 0.075 + Math.random() ** 3 * 0.36
            : key === "fire"
              ? 0.02 + Math.random() * 0.36
              : 0.009 + Math.random() * 0.06),
      );
    }
    const gain = context.createGain(),
      source = context.createBufferSource();
    source.buffer = buffer;
    source.loop = true;
    gain.gain.value = 0;
    source.connect(gain).connect(context.destination);
    source.start();
    return { source, gain };
  }
  for (const slider of all("[data-sound]"))
    slider.oninput = () => {
      const key = slider.dataset.sound;
      if (!+slider.value) {
        channels.get(key)?.source.stop();
        channels.delete(key);
        return;
      }
      if (!window.AudioContext) {
        slider.value = 0;
        showToast("Trình duyệt chưa hỗ trợ âm thanh nền.");
        return;
      }
      context ??= new AudioContext();
      context
        .resume()
        .catch(() => showToast("Hãy bật âm thanh trong trình duyệt."));
      if (!channels.has(key)) channels.set(key, channel(key));
      channels
        .get(key)
        .gain.gain.setTargetAtTime(
          +slider.value * 0.003,
          context.currentTime,
          0.025,
        );
    };
  function silence() {
    for (const { source } of channels.values()) source.stop();
    channels.clear();
    all("[data-sound]").forEach((el) => (el.value = 0));
    context?.close();
    context = null;
  }
  window.addEventListener("roomchange", () => {
    if (root.dataset.panel !== "focus") silence();
    tick();
  });
  window.addEventListener("pagehide", silence);
})();
