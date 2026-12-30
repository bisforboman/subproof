// Small pictures from the video, for the styles that show its shots: taken by a second, silent player, one at a time and
// only when asked for.
const HEIGHT = 120, KEPT = 400, WAITING = 40;

/** `ready()` is called when a picture asked for has come. */
export function stills(ready) {
  const video = document.createElement('video'), pictures = new Map();
  let url = null, waiting = [], busy = null;
  video.muted = true;
  video.preload = 'auto';

  function next() {
    if (busy !== null || !waiting.length || !video.videoWidth) return;
    busy = waiting.pop();   // the newest: what is looked at now
    video.currentTime = busy;
  }
  video.addEventListener('loadeddata', next);
  video.addEventListener('seeked', () => {
    if (busy === null) return;
    const picture = document.createElement('canvas');
    picture.height = HEIGHT;
    picture.width = Math.round(HEIGHT * video.videoWidth / video.videoHeight);
    picture.getContext('2d').drawImage(video, 0, 0, picture.width, picture.height);
    pictures.set(busy, picture);
    if (pictures.size > KEPT) pictures.delete(pictures.keys().next().value);
    busy = null;
    ready();
    next();
  });

  function close() {
    waiting = [];
    busy = null;
    pictures.clear();
    video.removeAttribute('src');
    video.load();
    if (url) URL.revokeObjectURL(url);
    url = null;
  }

  return {
    open(file) {
      close();
      url = URL.createObjectURL(file);
      video.src = url;
    },
    close,
    /** The picture at a time, a canvas, or null until it has come. */
    at(seconds) {
      const time = Math.round(seconds * 25) / 25, have = pictures.get(time);
      if (have) return have;
      if (url && time !== busy && !waiting.includes(time)) {
        waiting.push(time);
        if (waiting.length > WAITING) waiting.shift();
        next();
      }
      return null;
    },
    /** Width by height; 16:9 until it is known. */
    ratio: () => video.videoWidth ? video.videoWidth / video.videoHeight : 16 / 9,
  };
}
