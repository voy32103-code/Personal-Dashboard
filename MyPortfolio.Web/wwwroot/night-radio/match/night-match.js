/* Presentation only. No play(), src writes, network requests, authorization decisions or storage. */
(() => {
  "use strict";
  function init() {
    const panel = document.querySelector("body.nr .player-bar");
    const caption = panel?.querySelector(".nr-deck-caption");
    if (!caption || panel.hasAttribute("data-nrx-ready")) return;
    panel.dataset.nrxReady = "true";
    const extra = document.createElement("button");
    extra.type = "button";
    extra.className = "nrx-more";
    extra.setAttribute("aria-label", "Hàng đợi và âm lượng");
    extra.setAttribute("aria-expanded", "false");
    caption.append(extra);
    function toggle(open) {
      panel.classList.toggle("nrx-tray", open);
      extra.setAttribute("aria-expanded", String(open));
      extra.setAttribute("aria-label", open ? "Đóng hàng đợi" : "Hàng đợi và âm lượng");
    }
    extra.addEventListener("click", () => toggle(!panel.classList.contains("nrx-tray")));
    panel.addEventListener(
      "keydown",
      (event) => {
        if (
          event.key === "Escape" &&
          panel.classList.contains("nrx-tray") &&
          !document.querySelector("dialog[open]")
        ) {
          event.preventDefault();
          event.stopPropagation();
          toggle(false);
          extra.focus({ preventScroll: true });
        }
      },
      true,
    );
    panel.addEventListener("nrx-close", () => toggle(false));
    const small = window.matchMedia("(max-width:819px), (orientation:portrait)");
    small.addEventListener("change", () => toggle(false));
    extra.setAttribute("aria-controls", "nr-extras nr-queue");
  }
  if (document.readyState === "loading")
    document.addEventListener("DOMContentLoaded", init, { once: true });
  else init();
})();
