/**
 * LRC Lyrics Cleaner and Validator Helper
 * Shared between Create.cshtml and Edit.cshtml
 */
function cleanLRCContent(content, options) {
    const opts = Object.assign({
        keepEmptyTimestamps: true,  // Chủ đích: Giữ lại timestamp không chữ làm điểm ngắt interlude/khoảng lặng
        splitMultiTimestamps: true   // Tách dòng nhiều timestamp [t1][t2] thành các dòng độc lập cho player
    }, options);

    if (!content) return '';
    const lines = content.split(/\r?\n/);
    const cleanedLines = [];

    // Regex token timestamp: [MM:SS.ms], chấp nhận phút từ 2 chữ số trở lên (\d{2,}), ms 2 hoặc 3 chữ số (\d{2,3})
    const timestampTokenRegex = /\[(\d{2,}:\d{2}(?:[.:]\d{2,3})?)\]/g;
    // Regex timestamp cấp từ <MM:SS.ms>
    const wordLevelRegex = /<\d{2,}:\d{2}(?:[.:]\d{2,3})?>/g;

    lines.forEach(line => {
        const trimmedLine = line.trim();
        if (!trimmedLine) return;

        // Tìm chuỗi các timestamp ở đầu dòng
        const initialMatch = trimmedLine.match(/^(\s*\[\d{2,}:\d{2}(?:[.:]\d{2,3})?\])+/);
        if (!initialMatch) {
            // Bỏ qua metadata [ti:], [ar:], [al:], [by:] hoặc plain text không có timestamp
            return;
        }

        const timestampSection = initialMatch[0];
        const timestamps = [];
        let match;
        timestampTokenRegex.lastIndex = 0;
        while ((match = timestampTokenRegex.exec(timestampSection)) !== null) {
            timestamps.push(match[1]);
        }

        // Lấy nội dung lời bài hát sau phần timestamp
        let text = trimmedLine.slice(timestampSection.length);

        // Loại bỏ word-level timestamps <...>
        text = text.replace(wordLevelRegex, '');
        // Loại bỏ dấu sao hoặc ký tự trang trí
        text = text.replace(/\*/g, '');
        // Chuẩn hóa khoảng trắng
        text = text.replace(/\s+/g, ' ').trim();

        // Xử lý dòng timestamp không có chữ:
        // Nếu opts.keepEmptyTimestamps = false thì bỏ qua. Mặc định giữ lại làm điểm ngắt nhạc.
        if (!text && !opts.keepEmptyTimestamps) {
            return;
        }

        if (timestamps.length > 0) {
            if (opts.splitMultiTimestamps && timestamps.length > 1) {
                // Tách nhiều timestamp thành từng dòng độc lập
                timestamps.forEach(ts => {
                    cleanedLines.push(text ? `[${ts}] ${text}` : `[${ts}]`);
                });
            } else {
                const tsPrefix = timestamps.map(ts => `[${ts}]`).join('');
                cleanedLines.push(text ? `${tsPrefix} ${text}` : tsPrefix);
            }
        }
    });

    return cleanedLines.length ? cleanedLines.join('\n') : content.trim();
}

function isLrcFormat(content) {
    if (!content) return false;
    return /\[\d{2,}:\d{2}(?:[.:]\d{2,3})?\]/.test(content);
}

if (typeof window !== 'undefined') {
    window.cleanLRCContent = cleanLRCContent;
    window.isLrcFormat = isLrcFormat;
}

if (typeof module !== 'undefined' && module.exports) {
    module.exports = { cleanLRCContent, isLrcFormat };
}
