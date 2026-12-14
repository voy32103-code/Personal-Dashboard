// Ưu tiên thứ tự đã lưu nhưng giữ nguyên vị trí các mục mới, chưa từng sắp xếp.
function mergeOrder(current, saved) {
    const visible = new Set(current);
    const ordered = [...new Set(saved)].filter(id => visible.has(id));
    const known = new Set(ordered);
    let index = 0;
    return current.map(id => known.has(id) ? ordered[index++] : id);
}

function setupSongList(list, songs, isOwner, mode) {
    const key = 'portfolio:order:' + mode;
    const cards = new Map(Array.from(list.children, el => [Number(el.dataset.id), el]));
    const byId = new Map(songs.map(song => [song.id, song]));
    const readIds = () => Array.from(list.children, el => Number(el.dataset.id));
    let saved = [];
    let ids = readIds();

    function applyOrder(nextIds) {
        ids = nextIds;
        for (const id of ids) list.appendChild(cards.get(id));
        const ordered = ids.map(id => byId.get(id));
        songs.splice(0, songs.length, ...ordered);
        setPlaylist(songs);
    }

    if (!isOwner) {
        try {
            const value = JSON.parse(localStorage.getItem(key) || '[]');
            if (Array.isArray(value)) saved = value.filter(Number.isInteger);
        } catch { /* Bộ nhớ trình duyệt không khả dụng. */ }
        applyOrder(mergeOrder(ids, saved));
    } else {
        setPlaylist(songs);
    }
    if (typeof Sortable === 'undefined' || ids.length < 2) return;

    const sortable = Sortable.create(list, {
        animation: 150,
        ghostClass: 'sortable-ghost',
        onEnd: async event => {
            if (event.oldIndex === event.newIndex) return;
            const previous = ids;
            applyOrder(readIds());
            if (!isOwner) {
                const known = new Set(saved);
                const next = saved.concat(ids.filter(id => !known.has(id)));
                saved = mergeOrder(next, ids);
                if (!new URLSearchParams(location.search).get('SearchString')?.trim()) saved = ids;
                try {
                    localStorage.setItem(key, JSON.stringify(saved));
                } catch {
                    window.showToast('Trình duyệt không cho lưu thứ tự. Thay đổi chỉ áp dụng trên trang này.', 'warning');
                }
                return;
            }

            sortable.option('disabled', true);
            try {
                const response = await fetch('/?handler=Reorder', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': getAntiforgeryToken()
                    },
                    body: JSON.stringify(ids)
                });
                if (!response.ok || !(await response.json()).success) throw new Error();
            } catch {
                applyOrder(previous);
                window.showToast('Không lưu được thứ tự. Vui lòng tải lại trang và thử lại.', 'danger');
            } finally {
                sortable.option('disabled', false);
            }
        }
    });
}
