// Hidden game: pop the balloons with the logo of an edition and let the plain ones fly away.
import './game.scss';

const maxMistakes = 5;
const recordKey = 'amichiamoci-balloons-record';
const colors = ['#f2c54b', '#dc5455', '#89e31f', '#f68fb4', '#26ffce', '#00c6c5'];
// build.mjs replaces EDITIONS with the years found in the logo repository.
const editions = EDITIONS;

const byId = id => document.getElementById(id);
const sky = byId('sky');
const menu = byId('menu');
const balloons = new Set();

let running = false;
let over = true;
let score;
let mistakes;
let seconds;
let untilNext;
let lastFrame;
let lastLane;

const random = (min, max) => min + Math.random() * (max - min);
const pick = list => list[Math.floor(Math.random() * list.length)];

function readRecord() {
    try {
        return Number(localStorage.getItem(recordKey)) || 0;
    } catch {
        return 0;
    }
}

function saveRecord() {
    try {
        localStorage.setItem(recordKey, score);
    } catch {
        // The game also works when browser storage is disabled.
    }
}

function showStatus() {
    byId('score').textContent = score;
    byId('mistakes').textContent = '●'.repeat(maxMistakes - mistakes) + '○'.repeat(mistakes);
    byId('mistakes').setAttribute('aria-label', `Errori: ${mistakes} su ${maxMistakes}`);
}

function addMistake() {
    mistakes++;
    showStatus();
    if (mistakes === maxMistakes) {
        finish();
    }
}

function pop(balloon) {
    if (!running || !balloons.delete(balloon)) {
        return;
    }
    // The style sheet animates the fall to the bottom of the sky.
    balloon.element.classList.add('popped');
    balloon.y = sky.clientHeight;
    place(balloon);
    setTimeout(() => balloon.element.remove(), 700);
    if (balloon.year) {
        score++;
        showStatus();
    } else {
        addMistake();
    }
}

function addBalloon() {
    // The first balloon always has a logo, to show what to look for.
    const year = seconds === 0 || Math.random() < .65 ? pick(editions) : null;
    const element = document.createElement('button');
    element.type = 'button';
    element.className = 'balloon';
    if (year) {
        const logo = document.createElement('img');
        logo.src = `/assets/editions/${year}.webp`;
        logo.alt = '';
        logo.draggable = false;
        element.append(logo);
        element.dataset.year = year;
        element.setAttribute('aria-label', `Palloncino con il logo del ${year}`);
    } else {
        element.style.setProperty('--balloon-color', pick(colors));
        element.setAttribute('aria-label', 'Palloncino senza logo');
    }
    sky.append(element);

    // Consecutive balloons use different columns, so they do not cover each other.
    const lanes = Math.max(2, Math.floor(sky.clientWidth / (element.offsetWidth * 1.25)));
    let lane;
    do {
        lane = Math.floor(Math.random() * lanes);
    } while (lane === lastLane);
    lastLane = lane;

    const balloon = {
        element,
        year,
        x: (lane + .5) * sky.clientWidth / lanes - element.offsetWidth / 2,
        y: sky.clientHeight,
        // Part of the sky crossed in one second, which grows during the game.
        speed: Math.min(.16 + seconds * .002, .42) * random(.85, 1.15)
    };
    // Pointers pop on contact, while a click without a pointer comes from the keyboard.
    element.addEventListener('pointerdown', () => pop(balloon));
    element.addEventListener('click', event => event.detail === 0 && pop(balloon));
    balloons.add(balloon);
    place(balloon);
}

function place({ element, x, y }) {
    element.style.translate = `${x}px ${y}px`;
}

function frame(now) {
    if (!running) {
        return;
    }
    // A slow frame must not make the balloons jump.
    const elapsed = Math.min((now - lastFrame) / 1000, .1);
    lastFrame = now;
    untilNext -= elapsed;
    if (untilNext <= 0) {
        addBalloon();
        untilNext = Math.max(1.4 - seconds * .015, .45) * random(.7, 1.3);
    }
    seconds += elapsed;
    sky.parentElement.classList.toggle('night', isNight());

    for (const balloon of balloons) {
        balloon.y -= balloon.speed * sky.clientHeight * elapsed;
        place(balloon);
        if (balloon.y < -balloon.element.offsetHeight) {
            balloons.delete(balloon);
            balloon.element.remove();
            if (balloon.year) {
                addMistake();
            }
        }
    }
    requestAnimationFrame(frame);
}

/** The game starts by day with the light theme and at night with the dark one, then alternates every 30 seconds. */
function isNight() {
    const dark = document.documentElement.dataset.bsTheme === 'dark';
    return Math.floor((seconds ?? 0) / 30) % 2 === 0 ? dark : !dark;
}

function play() {
    if (over) {
        for (const balloon of balloons) {
            balloon.element.remove();
        }
        balloons.clear();
        over = false;
        score = 0;
        mistakes = 0;
        seconds = 0;
        untilNext = 0;
        showStatus();
    }
    menu.close();
    byId('pause').disabled = false;
    running = true;
    lastFrame = performance.now();
    requestAnimationFrame(frame);
}

function stop(title, text, action) {
    running = false;
    byId('pause').disabled = true;
    byId('menu-title').textContent = title;
    byId('menu-text').textContent = text;
    byId('play').textContent = action;
    menu.showModal();
}

function pause() {
    if (running) {
        stop('Pausa', `Hai ${score} ${score === 1 ? 'punto' : 'punti'}.`, 'Riprendi');
    }
}

function finish() {
    over = true;
    const record = readRecord();
    if (score > record) {
        saveRecord();
    }
    stop(
        score > record ? 'Nuovo record!' : 'Partita finita',
        `Hai scoppiato ${score} ${score === 1 ? 'palloncino' : 'palloncini'}. Il tuo record è ${Math.max(score, record)}.`,
        'Gioca ancora');
}

byId('play').addEventListener('click', play);
byId('pause').addEventListener('click', pause);
byId('exit').addEventListener('click', event => {
    // Going back also returns to the page that could not be loaded offline.
    if (history.length > 1) {
        event.preventDefault();
        history.back();
    }
});
// The menu always needs a choice, so Escape only pauses the game.
menu.addEventListener('cancel', event => event.preventDefault());
document.addEventListener('keydown', event => {
    if (event.key === 'Escape') {
        pause();
    }
});
document.addEventListener('visibilitychange', () => document.hidden && pause());
window.addEventListener('online', () => {
    byId('online').hidden = false;
});

function addStars() {
    for (let i = 0; i < 45; i++) {
        const star = document.createElement('span');
        star.style.left = `${random(1, 99)}%`;
        star.style.top = `${random(1, 99)}%`;
        star.style.scale = random(.4, 1.2);
        sky.querySelector('.stars').append(star);
    }
}

// Load the logos early, so that the first balloons are not empty.
for (const year of editions) {
    new Image().src = `/assets/editions/${year}.webp`;
}
addStars();
sky.parentElement.classList.toggle('night', isNight());
menu.showModal();
