// TapNi presentation: slide navigation, fit-to-screen scaling, counters, presenter notes and timer.
(() => {
  const stage = document.getElementById('stage');
  const slides = Array.from(stage.querySelectorAll('.slide'));
  const progressBar = document.getElementById('progressBar');
  const counter = document.getElementById('counter');
  const notes = document.getElementById('notes');
  const timer = document.getElementById('timer');
  const help = document.getElementById('help');
  const talkLimitSec = 5 * 60;

  let current = 0;
  let startedAt = null;

  // Keep the 1600×900 canvas whole on any screen.
  function fit() {
    const scale = Math.min(window.innerWidth / 1600, window.innerHeight / 900);
    stage.style.transform = `scale(${scale})`;
  }

  // 100 squares on the problem slide: 3 digital out of 100 (3,1% of procedures).
  const grid = document.getElementById('dotGrid');
  for (let i = 0; grid && i < 100; i += 1) {
    const dot = document.createElement('i');
    dot.style.setProperty('--i', String(i));
    if (i >= 97) dot.classList.add('on');
    grid.appendChild(dot);
  }

  const srNumber = (value, decimals) =>
    value.toLocaleString('sr-Latn-RS', { minimumFractionDigits: decimals, maximumFractionDigits: decimals });

  const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;

  function runCounters(slide) {
    slide.querySelectorAll('[data-count]').forEach((el) => {
      const target = Number(el.dataset.count);
      const decimals = Number(el.dataset.decimals || 0);
      if (reducedMotion) {
        el.textContent = srNumber(target, decimals);
        return;
      }
      const durationMs = 1400;
      const delayMs = 350;
      const began = performance.now() + delayMs;
      el.textContent = srNumber(0, decimals);
      const step = (now) => {
        if (!slide.classList.contains('is-active')) return;
        const t = Math.min(1, Math.max(0, (now - began) / durationMs));
        const eased = 1 - Math.pow(1 - t, 3);
        el.textContent = srNumber(target * eased, decimals);
        if (t < 1) requestAnimationFrame(step);
      };
      requestAnimationFrame(step);
    });
  }

  function show(index) {
    current = Math.max(0, Math.min(slides.length - 1, index));
    slides.forEach((slide, i) => slide.classList.toggle('is-active', i === current));
    const slide = slides[current];
    runCounters(slide);
    progressBar.style.width = `${((current + 1) / slides.length) * 100}%`;
    counter.textContent = `${current + 1} / ${slides.length}`;
    notes.textContent = slide.dataset.notes || '';
    if (current > 0 && startedAt === null) startedAt = Date.now();
    history.replaceState(null, '', `#${current + 1}`);
  }

  // Restart a slide's entrance animations when it is shown again.
  function replay() {
    const slide = slides[current];
    slide.classList.remove('is-active');
    void slide.offsetWidth;
    show(current);
  }

  function tick() {
    if (startedAt === null) return;
    const elapsed = Math.floor((Date.now() - startedAt) / 1000);
    timer.textContent = `${Math.floor(elapsed / 60)}:${String(elapsed % 60).padStart(2, '0')}`;
    timer.classList.toggle('over', elapsed > talkLimitSec);
  }

  document.addEventListener('keydown', (event) => {
    switch (event.key) {
      case 'ArrowRight': case 'PageDown': case ' ': case 'Enter':
        event.preventDefault(); show(current + 1); break;
      case 'ArrowLeft': case 'PageUp': case 'Backspace':
        event.preventDefault(); show(current - 1); break;
      case 'Home': show(0); break;
      case 'End': show(slides.length - 1); break;
      case 'f': case 'F':
        if (document.fullscreenElement) document.exitFullscreen(); else document.documentElement.requestFullscreen?.();
        break;
      case 'n': case 'N': notes.hidden = !notes.hidden; break;
      case 't': case 'T': timer.classList.toggle('is-hidden'); break;
      case 'r': case 'R': replay(); break;
      default: break;
    }
  });

  document.addEventListener('click', (event) => {
    if (event.target.closest('.notes')) return;
    show(event.clientX < window.innerWidth / 3 ? current - 1 : current + 1);
  });

  // Swipe on touch screens.
  let touchX = null;
  document.addEventListener('touchstart', (event) => { touchX = event.touches[0].clientX; }, { passive: true });
  document.addEventListener('touchend', (event) => {
    if (touchX === null) return;
    const dx = event.changedTouches[0].clientX - touchX;
    if (Math.abs(dx) > 40) show(current + (dx < 0 ? 1 : -1));
    touchX = null;
  });

  window.addEventListener('resize', fit);
  setTimeout(() => help.classList.add('is-faded'), 4000);
  setInterval(tick, 500);

  fit();
  const fromHash = Number(location.hash.slice(1));
  show(Number.isInteger(fromHash) && fromHash > 0 ? fromHash - 1 : 0);

  // Checking aid: index.html?t=4.5#4 freezes every animation of slide 4 at 4.5 s.
  const freezeAt = Number(new URLSearchParams(location.search).get('t'));
  if (freezeAt > 0) {
    requestAnimationFrame(() => {
      document.getAnimations().forEach((animation) => {
        animation.pause();
        animation.currentTime = freezeAt * 1000;
      });
      slides[current].querySelectorAll('[data-count]').forEach((el) => {
        el.textContent = srNumber(Number(el.dataset.count), Number(el.dataset.decimals || 0));
      });
    });
  }
})();
