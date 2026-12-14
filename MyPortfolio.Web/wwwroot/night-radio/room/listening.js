(() => {
  const { root, $, tracks, navigate } = window.roomUI;
  const map = $("#town-notice"),
    net = $("#network"),
    hear = $("#hear");
  const panel = () => root.dataset.panel;
  const query = () => new URL(location.href).searchParams.get("id");
  const path = (page, id) =>
    "/Room/" + page + (id ? "?id=" + encodeURIComponent(id) : "");
  const socket =
    window.signalR &&
    new signalR.HubConnectionBuilder()
      .withUrl("/musicHub")
      .withAutomaticReconnect()
      .build();
  if (!socket) {
    map.textContent = net.textContent =
      "Không tải được SignalR. Kiểm tra mạng và tải lại trang.";
    $("#new-room").disabled = true;
    if (panel() === "listen") navigate(path("map", query()));
    return;
  }
  let starting,
    active,
    version = 0,
    revision = 0,
    leader,
    latest,
    seekTimer,
    joining = false,
    placesHash,
    received;
  const online = () => socket.state === "Connected";
  const element = (tag, text, cls) => {
    const el = document.createElement(tag);
    if (text != null) el.textContent = text;
    if (cls) el.className = cls;
    return el;
  };
  async function connect() {
    if (online()) return;
    if (socket.state === "Disconnected" && !starting)
      starting = socket.start().finally(() => (starting = null));
    await starting;
    if (!online()) throw new Error();
  }
  function notice() {
    net.textContent = "Mất kết nối. Đang kết nối lại…";
    map.textContent = "Chưa kết nối được. Đang thử lại…";
    placesHash = null;
  }
  async function list() {
    if (panel() !== "map") return;
    try {
      await connect();
      const rooms = await socket.invoke("ListRooms");
      if (panel() !== "map") return;
      const hash = JSON.stringify([rooms, query()]);
      if (hash === placesHash) return;
      placesHash = hash;
      const selected = rooms.find((r) => r.id === query());
      if (selected) rooms.unshift(...rooms.splice(rooms.indexOf(selected), 1));
      map.textContent =
        query() && !selected
          ? "Phòng này đã đóng. Hãy chọn phòng khác hoặc tạo phòng mới."
          : rooms.length
            ? ""
            : "Phố còn yên tĩnh. Mở phòng đầu tiên nhé!";
      $("#places").replaceChildren(
        ...rooms.map((r, i) => {
          const item = element("div", null, "place");
          const preview = element("a", r.name + " · " + r.count);
          preview.href = path("map", r.id);
          preview.setAttribute(
            "aria-label",
            r.name + " · " + r.count + " người, xem phòng",
          );
          preview.title = r.name + " · " + r.count + " người";
          if (r === selected) {
            item.classList.add("chosen");
            const image = element("img");
            image.alt = "";
            image.src = "/night-radio/room/friends.webp";
            const title = element("strong", r.name);
            const count = element("small", r.count + " người đang nghe");
            const join = element("button", "Vào phòng", "key peach");
            join.onclick = () => enter(r.id);
            item.append(image, title, count, join);
          } else item.append(preview);
          if (i >= 3) item.classList.add("extra");
          return item;
        }),
      );
    } catch {
      notice();
    }
  }
  const create = $("#create-room");
  $("#new-room").onclick = () => {
    create.showModal();
    create.querySelector("input").focus();
  };
  create.querySelector("button").onclick = () => create.close();
  create.querySelector("form").onsubmit = (e) => {
    e.preventDefault();
    const field = create.querySelector("input");
    if (!field.value.trim()) return;
    const name = field.value.trim();
    field.value = "";
    create.close();
    enter(null, name);
  };
  function reset() {
    clearTimeout(seekTimer);
    active = leader = latest = null;
    revision = version = 0;
    hear.hidden = true;
    $("#messages").replaceChildren();
    $("#send input").value = "";
    $("#members").textContent = "";
    $("#headcount").textContent = "";
    $("#party-title").textContent = "Nghe chung";
    tabs(false);
  }
  async function leave() {
    const id = active;
    reset();
    if (id && online())
      try {
        await socket.invoke("LeaveRoom", id);
      } catch {
        await socket.stop();
      }
  }
  async function enter(id, name, rejoin = false) {
    if (joining) return;
    joining = true;
    try {
      await connect();
      if ((rejoin && active !== id) || (!rejoin && panel() !== "map")) return;
      const state = await socket.invoke(
        id ? "JoinRoom" : "CreateRoom",
        id || name,
      );
      if (rejoin ? active !== id : panel() !== "map") {
        await socket.invoke("LeaveRoom", state.id);
        return;
      }
      active = state.id;
      version = revision = 0;
      if (!rejoin) navigate(path("listen", active));
      net.textContent = "";
      apply(state);
      if (!state.music) {
        if (audio.src && !id) publish();
        else if (id) {
          audio.pause();
          updatePlayIcon(false);
        }
      }
    } catch {
      if (rejoin) {
        reset();
        navigate(path("map", id));
      }
      placesHash = null;
      if (online())
        map.textContent = "Không thể vào phòng. Hãy chọn lại phòng đang mở.";
      else notice();
    } finally {
      joining = false;
    }
  }
  function renderQueue() {
    $("#shared-queue").replaceChildren(
      ...playlist.map((song, i) => {
        const row = element("div"),
          play = element(
            "button",
            (currentIndex === i && !audio.paused ? "Ⅱ  " : "▶  ") + song.title,
          );
        play.onclick = () => playOrToggle(song, playlist);
        row.append(play);
        if (i > 0) {
          const up = element("button", "↑");
          up.setAttribute("aria-label", "Đưa " + song.title + " lên");
          up.onclick = () => {
            const order = [...playlist];
            [order[i], order[i - 1]] = [order[i - 1], order[i]];
            setPlaylist(order);
            renderQueue();
            window.dispatchEvent(new CustomEvent("nrx-track"));
            publish();
          };
          row.append(up);
        }
        return row;
      }),
    );
    if (!playlist.length)
      $("#shared-queue").textContent = "Kệ băng chưa có bài hát.";
  }
  function tabs(queue) {
    $("#messages").hidden = $("#send").hidden = queue;
    $("#shared-queue").hidden = !queue;
    $("#show-chat").setAttribute("aria-pressed", !queue);
    $("#show-queue").setAttribute("aria-pressed", queue);
    if (queue) renderQueue();
  }
  $("#show-chat").onclick = () => tabs(false);
  $("#show-queue").onclick = () => tabs(true);
  $("#send").onsubmit = async (e) => {
    e.preventDefault();
    const field = $("#send input"),
      text = field.value.trim();
    if (!text || !active) return;
    try {
      await socket.invoke("Chat", active, text);
      if (field.value.trim() === text) field.value = "";
      field.focus();
    } catch {
      showToast("Chưa gửi được. Hãy kiểm tra kết nối và tin nhắn.");
    }
  };
  $("#invite").onclick = async () => {
    const url = location.origin + path("map", active);
    try {
      await navigator.clipboard.writeText(url);
      showToast("Đã sao chép liên kết mời.");
    } catch {
      const dialog = $("#link-dialog"),
        field = dialog.querySelector("input");
      field.value = url;
      dialog.showModal();
      field.select();
    }
  };
  $("#leave").onclick = () => navigate("/Room/map");

  function apply(state) {
    if (state.id !== active || state.version <= version) return;
    version = state.version;
    leader = state.leader;
    $("#party-title").textContent = state.name;
    $("#headcount").textContent = state.people.length + " người đang nghe";
    $("#members").textContent = state.people.join(" · ");
    const messages = $("#messages"),
      bottom =
        messages.scrollHeight - messages.scrollTop - messages.clientHeight < 60;
    messages.replaceChildren(
      ...state.messages.map((line) => {
        const row = element("div"),
          img = element("img"),
          body = element("p");
        img.alt = "";
        img.src = "/night-radio/room/guest-" + line.avatar + ".webp";
        body.append(
          element("strong", line.name),
          document.createTextNode(line.text),
        );
        row.append(img, body);
        return row;
      }),
    );
    if (!state.messages.length)
      messages.textContent = "Gửi lời chào đầu tiên nhé!";
    if (bottom) messages.scrollTop = messages.scrollHeight;
    const m = state.music;
    if (m && m.revision > revision) {
      revision = m.revision;
      latest = m;
      received =
        performance.now() -
        (Date.parse(state.serverTime) - Date.parse(m.updated));
      if (m.sender !== socket.connectionId) sync();
    }
    renderQueue();
  }
  async function sync() {
    const m = latest;
    if (!m) return;
    clearTimeout(seekTimer);
    const order = m.queue
      .map((id) => tracks.find((t) => t.id === id))
      .filter(Boolean);
    const song = order.find((t) => t.id === m.track);
    if (!song) {
      audio.pause();
      net.textContent =
        "Bài hát đã thay đổi. Tải lại trang để cập nhật kệ băng.";
      return;
    }
    setPlaylist(order);
    currentIndex = playlist.indexOf(song);
    pendingPlay = null;
    loadSong(song, true);
    const time =
      m.position + (m.playing ? (performance.now() - received) / 1000 : 0);
    if (Math.abs(audio.currentTime - time) > 0.15) audio.currentTime = time;
    hear.hidden = true;
    try {
      if (m.playing) await audio.play();
      else audio.pause();
      if (m === latest) updatePlayIcon(m.playing);
    } catch {
      if (m === latest && m.playing) {
        hear.hidden = false;
        updatePlayIcon(false);
      }
    }
  }
  hear.onclick = sync;
  function publish() {
    if (!active || !online() || !playlist.length) return;
    clearTimeout(seekTimer);
    const song = playlist[currentIndex] || playlist[0];
    const queue = playlist.map((s) => s.id);
    if (queue.length > 500) {
      queue.length = 500;
      if (!queue.includes(song.id)) queue[499] = song.id;
    }
    socket
      .invoke(
        "PlayQueue",
        active,
        song.id,
        queue,
        !audio.paused,
        audio.currentTime,
      )
      .catch(() =>
        showToast(
          "Không thể đồng bộ. Hãy kiểm tra kết nối hoặc tải lại kệ băng.",
        ),
      );
  }
  window.nightParty = {
    publish,
    seek() {
      if (active) {
        clearTimeout(seekTimer);
        seekTimer = setTimeout(publish, 150);
      }
    },
    onEnd() {
      return !!active && leader !== socket.connectionId;
    },
  };
  window.addEventListener("playerPlayStateChange", () => {
    if (active) renderQueue();
  });
  socket.on("RoomState", apply);
  socket.onreconnecting(notice);
  window.addEventListener("pageshow", (e) => {
    if (e.persisted) {
      if (active) enter(active, null, true);
      else list();
    }
  });
  socket.onreconnected(() => {
    if (active) enter(active, null, true);
    else list();
  });
  socket.onclose(() => {
    if (active) notice();
  });
  function navigateRoom() {
    placesHash = null;
    if (panel() === "listen" && (!active || query() !== active)) {
      history.replaceState(null, "", path("map", query()));
      window.dispatchEvent(new PopStateEvent("popstate"));
      return;
    }
    if (panel() !== "listen" && active) leave().then(list);
    else list();
  }
  window.addEventListener("roomchange", navigateRoom);
  window.addEventListener("pagehide", () => socket.stop());
  setInterval(() => {
    if (document.hidden) return;
    if (active && socket.state === "Disconnected") enter(active, null, true);
    else if (!active) list();
  }, 3500);
  navigateRoom();
})();
