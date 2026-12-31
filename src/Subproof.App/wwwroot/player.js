// The video, played by the browser from the file where it is, with the subtitles on it as the browser's own text track:
// they show in full screen too, and the player's subtitle button turns them off.

// As in Checks.cs. The last two kinds, WebVTT's times inside a text and {\an8}, have no name.
const TAG = /<(\/?)(i|b|u|s|font|c|v|lang|ruby|rt)(?:[\s.][^>]*)?>|<(?:\d+:)?\d\d:\d\d\.\d{3}>|\{\\[^}]*\}/gi;
export const withoutTags = text => text.replace(TAG, '');
const escape = text => text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');

/** A subtitle's text as a WebVTT cue's: the tags WebVTT has are kept, others left out, the rest as text. */
export function cueText(text) {
  let out = '', from = 0;
  for (const tag of text.matchAll(TAG)) {
    const name = tag[2]?.toLowerCase();
    out += escape(text.slice(from, tag.index));
    if (['i', 'b', 'u'].includes(name)) out += `<${tag[1]}${name}>`;
    else if (name && name !== 's' && name !== 'font') out += tag[0];
    from = tag.index + tag[0].length;
  }
  return out + escape(text.slice(from));
}

// A WebVTT cue's settings, such as line:0 align:start. One that is wrong is left out, as browsers do.
function place(cue, settings) {
  for (const setting of settings.split(/\s+/)) {
    const [name, value = ''] = setting.split(/:(.*)/), [first, align] = value.split(',');
    try {
      if (name === 'line' && /^(-?\d+|[\d.]+%)$/.test(first)) {
        cue.snapToLines = !first.endsWith('%');
        cue.line = parseFloat(first);
        if (align) cue.lineAlign = align;
      } else if (name === 'position' && first.endsWith('%')) {
        cue.position = parseFloat(first);
        if (align) cue.positionAlign = align;
      } else if (name === 'size' && first.endsWith('%')) cue.size = parseFloat(first);
      else if (name === 'align') cue.align = value;
      else if (name === 'vertical') cue.vertical = value;
    } catch { /* out of range */ }
  }
}

/** `changed(name, problem)` is called with the file's name once it plays, or null, and what is wrong if it doesn't. */
export function player({ video, changed }) {
  const track = video.addTextTrack('subtitles', 'Subtitles');
  track.mode = 'showing';
  let file = null, url = null, ready = false;

  function close(problem) {
    file = null;
    ready = false;
    video.removeAttribute('src');
    video.load();
    if (url) URL.revokeObjectURL(url);
    url = null;
    changed(null, problem);
  }

  video.addEventListener('loadedmetadata', () => {
    ready = true;
    changed(file.name, video.videoWidth ? null : `${file.name} has no picture this browser can show, only its sound.`);
  });
  video.addEventListener('error', () => {
    if (!file) return;   // closed
    close(`This browser can't play ${file.name}. An MP4 with H.264 video plays almost everywhere; ProRes, MXF and many MKV files don't.`);
  });

  let watching = 0;   // the frame request of the subtitle played on its own

  return {
    open(picked) {
      if (url) URL.revokeObjectURL(url);
      file = picked;
      ready = false;
      url = URL.createObjectURL(picked);
      video.src = url;
    },
    close: () => close(),
    name: () => ready ? file.name : null,

    subtitles(list) {
      while (track.cues?.length) track.removeCue(track.cues[0]);
      for (const s of list) {
        if (s.end <= s.start) continue;
        const cue = new VTTCue(s.start, s.end, cueText(s.text));
        if (/\{\\an?[789]\}/.test(s.text)) cue.line = 0;   // placed at the top
        if (s.settings) place(cue, s.settings);
        track.addCue(cue);
      }
    },

    // Just inside the subtitle, so that it is on screen even when the seek lands a little early.
    show({ start, end }) {
      video.currentTime = start + Math.max(0, Math.min(0.05, (end - start) / 2));
    },

    // Just this one: from its start, and stopped on its last moment. Paused or moved elsewhere on the way, it is let go.
    play({ start, end }) {
      cancelAnimationFrame(watching);
      video.currentTime = start;
      video.play().catch(() => {});
      const watch = () => {
        const time = video.currentTime;
        if (video.paused || time < start - 0.1 || time > end + 1) return;
        if (time < end) watching = requestAnimationFrame(watch);
        else {
          video.pause();
          video.currentTime = Math.max(start, end - 0.02);
        }
      };
      watching = requestAnimationFrame(watch);
    },
  };
}
