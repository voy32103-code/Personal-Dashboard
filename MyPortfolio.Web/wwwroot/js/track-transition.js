// One player and one queue. Only the next recording gets a temporary, detached buffer.
window.trackTransition = (() => {
  const preloadSeconds = 15;
  const overlap = 0.2;
  let buffer, index, timer, level, fading = false, blocked = false;

  function stopTimer() {
    clearInterval(timer);
    timer = null;
  }

  function cancel() {
    stopTimer();
    if (fading) audio.volume = level;
    fading = false;
    blocked = false;
    if (!buffer) return;
    buffer.pause();
    buffer.removeAttribute("src");
    buffer.load();
    buffer = null;
  }

  function enabled() {
    return playlist.length > 1 && currentIndex >= 0 && !isRepeat &&
      !window.nightParty?.onEnd() && !navigator.connection?.saveData;
  }

  function prepare() {
    if (blocked || audio.paused || audio.seeking || !Number.isFinite(audio.duration) || !enabled()) return;
    const left = audio.duration - audio.currentTime;
    if (left <= 0 || left > preloadSeconds) return;
    if (!buffer) {
      index = isShuffle ? getNextShuffleIndex() : (currentIndex + 1) % playlist.length;
      buffer = new Audio();
      buffer.preload = "auto";
      buffer.src = playlist[index].audioUrl;
    }
    // timeupdate alone fires too infrequently to time a short transition.
    if (!timer && left < 1 && !buffer.error) timer = setInterval(mix, 16);
  }

  function mix() {
    if (!buffer || audio.ended) return stopTimer();
    if (audio.paused || audio.seeking || !enabled()) return cancel();
    const left = audio.duration - audio.currentTime;
    if (left > overlap || buffer.readyState < 3) return;
    if (!fading) {
      // Some mobile browsers only allow the system to change the volume.
      const next = buffer;
      next.volume = 0;
      if (next.volume !== 0) {
        // Reuse the element unlocked by the user's gesture on mobile.
        cancel();
        blocked = true;
        return;
      }
      if (next.duration < 1) {
        blocked = true;
        return stopTimer();
      }
      level = audio.volume;
      next.muted = audio.muted;
      fading = true;
      next.play().catch(() => {
        if (buffer !== next) return;
        cancel();
        blocked = true;
      });
    }
    if (buffer.currentTime <= 0) return;
    const angle = Math.max(0, 1 - left / overlap) * Math.PI / 2;
    audio.volume = level * Math.cos(angle);
    buffer.volume = level * Math.sin(angle);
  }

  function take(song) {
    if (!buffer || buffer.error || playlist[index]?.id !== song.id ||
        buffer.getAttribute("src") !== song.audioUrl || isRepeat) {
      cancel();
      return null;
    }
    const next = buffer;
    buffer = null;
    cancel();
    next.volume = audio.volume;
    next.muted = audio.muted;
    return next;
  }

  onPlayer("playing", prepare);
  onPlayer("timeupdate", prepare);
  onPlayer("seeking", cancel);
  onPlayer("pause", () => {
    if (!audio.ended) cancel();
  });
  onPlayer("waiting", () => {
    if (fading) cancel();
  });
  window.addEventListener("pagehide", cancel);
  return {
    take, cancel,
    nextIndex: () => buffer ? index : null,
    get volume() { return fading ? level : audio.volume; },
    setVolume(value) {
      if (fading) {
        level = value;
        mix();
      } else audio.volume = value;
    }
  };
})();
