// Read the selected file locally. No path or metadata is sent until the owner submits.
window.readMusicTags = async (file) => {
  function clean(text, max) {
    let value = String(text || "").replaceAll("\0", "").trim();
    // RIFF INFO has no encoding marker. Some encoders put UTF-8 in Latin-1 fields.
    if (/\.wav$/i.test(file.name) && /[\x80-\xff]/.test(value) && !/[^\x00-\xff]/.test(value)) {
      try {
        const bytes = Uint8Array.from(value, c => c.charCodeAt(0));
        value = new TextDecoder("utf-8", {fatal:true}).decode(bytes);
      } catch { /* Keep legitimate Latin-1. */ }
    }
    return value.slice(0, max);
  }
  const fallback = clean(file.name.replace(/\.[^.]+$/, ""), 200);
  const result = {title: fallback, artist: "", album: "", cover: null, note: ""};
  try {
    const {common} = await NightTags.parseBlob(file, {duration: false});
    result.title = clean(common.title, 200) || fallback;
    result.artist = clean(common.artist || common.artists?.join(", ") || common.albumartist, 300);
    result.album = clean(common.album, 300);
    const art = NightTags.selectCover(common.picture);
    if (art) {
      const type = art.format.toLowerCase();
      const ext = {"image/jpeg":"jpg","image/jpg":"jpg","image/png":"png","image/webp":"webp"}[type];
      if (ext && art.data.byteLength <= 10 * 1024 * 1024) {
        result.cover = new File([art.data], "cover." + ext, {type});
      } else {
        result.note = "Ảnh bìa quá lớn hoặc không hỗ trợ. Sẽ dùng bìa mặc định.";
      }
    }
  } catch {
    result.note = "Không đọc được thẻ nhạc. Hãy kiểm tra thông tin.";
  }
  return result;
};
