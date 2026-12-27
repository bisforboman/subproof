// The video, played by the browser from the file where it is, with the subtitles on it as the browser's own text track:
// they show in full screen too, and the player's subtitle button turns them off.

const TAG = /<(\/?)([a-z]+)[^>]*>|\{\\[^}]*\}/gi;
const escape = text => text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');

/** A SubRip text as a WebVTT cue's: italics, bold and underlining kept, other tags left out, the rest as text. */
export function cueText(text) {
  let out = '', from = 0;
  for (const tag of text.matchAll(TAG)) {
    const name = tag[2]?.toLowerCase();
    if (name && !['i', 'b', 'u', 's', 'font'].includes(name)) continue;   // not a tag SubRip knows: text
    out += escape(text.slice(from, tag.index));
    if (['i', 'b', 'u'].includes(name)) out += `<${tag[1]}${name}>`;
    from = tag.index + tag[0].length;
  }
  return out + escape(text.slice(from));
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
        track.addCue(cue);
      }
    },

    // Just inside the subtitle, so that it is on screen even when the seek lands a little early.
    show({ start, end }) {
      video.currentTime = start + Math.max(0, Math.min(0.05, (end - start) / 2));
    },
  };
}
