/**
 * LRC Lyrics Cleaner and Validator Helper
 * Shared between Create.cshtml and Edit.cshtml
 */
function cleanLRCContent(content) {
    if (!content) return '';
    const lines = content.split(/\r?\n/);
    const cleanedLines = [];

    lines.forEach(line => {
        // Match pattern: [MM:SS.ms] text, accepting 2 or 3 digits for milliseconds (\d{2,3})
        // Metadata tags like [ti:], [ar:], [al:], [by:], [offset:] are naturally skipped
        const match = line.match(/^\s*\[(\d{2}:\d{2}\.\d{2,3})\]\s*(.+)$/);

        if (match) {
            const timestamp = match[1];
            let text = match[2];

            // Remove word-level timestamps like <00:12.73> or <00:12.734>
            text = text.replace(/<\d{2}:\d{2}(?:\.\d{2,3})?>/g, '');

            // Remove asterisks and clean special chars
            text = text.replace(/\*/g, '');

            // Clean up extra spaces
            text = text.replace(/\s+/g, ' ').trim();

            // Skip empty lines
            if (text) {
                cleanedLines.push('[' + timestamp + '] ' + text);
            }
        }
    });

    return cleanedLines.join('\n');
}

function isLrcFormat(content) {
    if (!content) return false;
    return /\[\d{2}:\d{2}\.\d{2,3}\]/.test(content);
}

if (typeof window !== 'undefined') {
    window.cleanLRCContent = cleanLRCContent;
    window.isLrcFormat = isLrcFormat;
}

if (typeof module !== 'undefined' && module.exports) {
    module.exports = { cleanLRCContent, isLrcFormat };
}
