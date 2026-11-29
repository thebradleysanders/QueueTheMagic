import { computed } from 'vue';

export const DAYS = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
export const SHORT = { Sunday: 'Sun', Monday: 'Mon', Tuesday: 'Tue', Wednesday: 'Wed', Thursday: 'Thu', Friday: 'Fri', Saturday: 'Sat' };

const SUN = ['dawn', 'sunrise', 'sunset', 'dusk'];
export const isSun = v => SUN.includes(String(v ?? '').toLowerCase().replace(/\s/g, ''));

/** A config field that holds JSON, as a read/write computed list. */
export function jsonList(cfg, key) {
    return computed({
        get: () => {
            try {
                const v = JSON.parse(cfg[key] || '[]');
                return Array.isArray(v) ? v : [];
            } catch {
                return [];
            }
        },
        set: v => {
            cfg[key] = JSON.stringify(v);
        }
    });
}

export const isoLocal = d => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
export const todayIso = () => isoLocal(new Date());
export function parseIso(iso) {
    const [y, m, d] = String(iso || '').split('-').map(Number);
    return y ? new Date(y, m - 1, d) : null;
}
export const dayOf = iso => {
    const d = parseIso(iso);
    return d ? DAYS[d.getDay()] : null;
};
export const prettyDate = (iso, opts = { weekday: 'short', month: 'short', day: 'numeric' }) => parseIso(iso)?.toLocaleDateString(undefined, opts) ?? '';

/** "17:30" → "5:30 PM", "Dusk" + 15 → "Dusk +15 min" */
export function fmtTime(v, offset = 0) {
    if (!v) return '';
    if (isSun(v)) return v + (offset ? ` ${offset > 0 ? '+' : '-'}${Math.abs(offset)} min` : '');
    const [h, m] = String(v).split(':').map(Number);
    if (isNaN(h)) return v;
    if (h >= 24) return 'midnight';
    return `${h % 12 || 12}${m ? ':' + String(m).padStart(2, '0') : ''} ${h >= 12 ? 'PM' : 'AM'}`;
}

/** Look key used by LookPicker: "playlist:Name" / "sequence:Name" / '' */
export const lookKey = (name, type) => (name ? `${type || 'playlist'}:${name}` : '');
export function splitLook(key) {
    const i = (key || '').indexOf(':');
    return i < 0 ? { name: '', type: 'playlist' } : { type: key.slice(0, i), name: key.slice(i + 1) };
}
