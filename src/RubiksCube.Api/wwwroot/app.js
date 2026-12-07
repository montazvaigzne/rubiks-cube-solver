// Frontend for the Rubik's Cube Solver
// Three views: upload the six photos, check the colours, read the solution
// All cube logic (recognition, validation, solving) lives in the API

const FACE_KEYS = ['up', 'right', 'front', 'down', 'left', 'back'];

const FACE_NAMES = {
    up: 'Up', right: 'Right', front: 'Front',
    down: 'Down', left: 'Left', back: 'Back'
};

// Where every face sits in the 3 x 4 net, as [row, column]
const FACE_PLACEMENT = {
    back: [1, 2],
    up: [2, 2],
    left: [3, 1], front: [3, 2], right: [3, 3],
    down: [4, 2]
};

const COLOURS = ['white', 'yellow', 'red', 'orange', 'blue', 'green'];

// The colour each face must have in the fixed orientation
const CENTRE_COLOURS = ['white', 'red', 'green', 'yellow', 'orange', 'blue'];

const HEX = {
    white: '#f2f4f8',
    yellow: '#ffd60a',
    red: '#e03131',
    orange: '#ff8a1f',
    blue: '#1f6feb',
    green: '#2fbf71',
    slice: '#8b98ab'
};

const MAX_PHOTO_BYTES = 4 * 1024 * 1024;

const state = {
    originals: {},     // face key -> File exactly as the user picked it
    photos: {},        // face key -> File that is sent to the server (maybe cropped)
    previews: {},      // face key -> object URL
    stickers: [],      // 54 colours in net order
    selectedColour: 'white',
    unsure: [],        // sticker indices the recogniser was not sure about
    warnings: [],
    solution: null
};

const elements = {
    alert: document.getElementById('alert'),
    stepbar: document.getElementById('stepbar'),
    uploadNet: document.getElementById('upload-net'),
    recognise: document.getElementById('recognise'),
    manual: document.getElementById('manual'),
    uploadStatus: document.getElementById('upload-status'),
    cubeNet: document.getElementById('cube-net'),
    palette: document.getElementById('palette'),
    counts: document.getElementById('counts'),
    issues: document.getElementById('issues'),
    solve: document.getElementById('solve'),
    backUpload: document.getElementById('back-upload'),
    stages: document.getElementById('stages'),
    legend: document.getElementById('legend'),
    summary: document.getElementById('solution-summary'),
    restart: document.getElementById('restart'),

    cubeViewport: document.getElementById('cube-viewport'),
    cubeScene: document.getElementById('cube-scene'),
    cubeCaption: document.getElementById('cube-caption'),
    cubePrev: document.getElementById('cube-prev'),
    cubePlay: document.getElementById('cube-play'),
    cubeNext: document.getElementById('cube-next'),
    cubeSpeed: document.getElementById('cube-speed'),
    cubeResetView: document.getElementById('cube-reset-view'),

    cropModal: document.getElementById('crop-modal'),
    cropTitle: document.getElementById('crop-title'),
    cropStage: document.getElementById('crop-stage'),
    cropImage: document.getElementById('crop-image'),
    cropBox: document.getElementById('crop-box'),
    cropSize: document.getElementById('crop-size'),
    cropApply: document.getElementById('crop-apply'),
    cropWhole: document.getElementById('crop-whole'),

    openGuide: document.getElementById('open-guide'),
    guideModal: document.getElementById('guide-modal'),
    guideTabs: document.getElementById('guide-tabs'),
    guideScene: document.getElementById('guide-scene'),
    guideStepTitle: document.getElementById('guide-step-title'),
    guideStepText: document.getElementById('guide-step-text'),
    guidePhoto: document.getElementById('guide-photo'),
    guidePrev: document.getElementById('guide-prev'),
    guideReplay: document.getElementById('guide-replay'),
    guideNext: document.getElementById('guide-next'),
    guideClose: document.getElementById('guide-close')
};

/* Views */

function showView(name) {
    for (const view of document.querySelectorAll('.view')) {
        view.hidden = view.id !== `view-${name}`;
    }

    for (const step of elements.stepbar.children) {
        step.classList.toggle('current', step.dataset.step === name);
    }

    hideError();
    window.scrollTo({ top: 0, behavior: 'smooth' });
}

function showError(message) {
    elements.alert.textContent = message;
    elements.alert.hidden = false;
}

function hideError() {
    elements.alert.hidden = true;
}

/* Upload the photos */

function buildUploadSlots() {
    FACE_KEYS.forEach((key, face) => {
        const [row, column] = FACE_PLACEMENT[key];

        const slot = document.createElement('div');
        slot.className = 'slot';
        slot.style.gridRow = row;
        slot.style.gridColumn = column;

        slot.innerHTML = `
            <div class="face-head">
                <span class="face-name">${FACE_NAMES[key]}</span>
                <button class="slot-help" title="How to hold the cube for this photo">?</button>
                <button class="slot-crop" title="Crop this photo" hidden>Crop</button>
            </div>
            <label class="slot-body">
                <input type="file" accept="image/jpeg,image/png">
                <span class="slot-hint"><span class="plus">+</span>Add photo</span>
                <span class="slot-badge" hidden>photo added</span>
            </label>
            <div class="slot-expected"><i class="c-${CENTRE_COLOURS[face]}"></i>${CENTRE_COLOURS[face]} face</div>
        `;

        const input = slot.querySelector('input');
        input.addEventListener('change', () => {
            if (input.files.length > 0) setPhoto(key, input.files[0]);
        });

        // The crop can be redone at any time from the untouched photo
        slot.querySelector('.slot-crop').addEventListener('click', () => openCrop(key));
        slot.querySelector('.slot-help').addEventListener('click', () => openGuide(key));

        // Drag and drop works on the whole slot
        slot.addEventListener('dragover', event => {
            event.preventDefault();
            slot.classList.add('dragover');
        });

        slot.addEventListener('dragleave', () => slot.classList.remove('dragover'));

        slot.addEventListener('drop', event => {
            event.preventDefault();
            slot.classList.remove('dragover');

            const file = event.dataTransfer.files[0];
            if (file) setPhoto(key, file);
        });

        elements.uploadNet.appendChild(slot);
    });
}

function setPhoto(key, file) {
    // Wrong file type
    const isImage = file.type === 'image/jpeg' || file.type === 'image/png'
        || /\.(jpe?g|png)$/i.test(file.name);

    if (!isImage) {
        showError(`"${file.name}" is not a JPG or PNG photo.`);
        return;
    }

    // Photo too large
    if (file.size > MAX_PHOTO_BYTES) {
        showError(`"${file.name}" is larger than 4 MB. Please use a smaller photo.`);
        return;
    }

    hideError();

    // Keep the untouched photo, so the crop can always be redone or undone
    state.originals[key] = file;

    // Cropping is optional: the modal opens right away and closing it keeps
    // the whole photo, which is also the fastest path when the photo is good
    openCrop(key, true);
}

// Stores the file that is actually sent to the server and shows it in its slot
function applyPhoto(key, file) {
    state.photos[key] = file;

    if (state.previews[key]) URL.revokeObjectURL(state.previews[key]);
    state.previews[key] = URL.createObjectURL(file);

    const slot = elements.uploadNet.children[FACE_KEYS.indexOf(key)];
    slot.classList.add('done');

    let preview = slot.querySelector('.slot-preview');
    if (!preview) {
        preview = document.createElement('img');
        preview.className = 'slot-preview';
        preview.alt = `${FACE_NAMES[key]} face photo`;
        slot.querySelector('.slot-body').prepend(preview);
    }

    preview.src = state.previews[key];
    slot.querySelector('.slot-hint').hidden = true;
    slot.querySelector('.slot-badge').hidden = false;
    slot.querySelector('.slot-crop').hidden = false;

    updateUploadStatus();
}

function updateUploadStatus() {
    const count = Object.keys(state.photos).length;

    elements.uploadStatus.textContent = `${count} of 6 photos`;
    elements.recognise.disabled = count !== 6;
}

async function recognisePhotos() {
    const form = new FormData();

    for (const key of FACE_KEYS) {
        form.append(key, state.photos[key], state.photos[key].name);
    }

    elements.recognise.disabled = true;
    elements.uploadStatus.textContent = 'Reading the colours…';

    try {
        const response = await fetch('/api/cube/recognize', { method: 'POST', body: form });
        const data = await response.json();

        if (!response.ok) {
            showError(data.message ?? 'The photos could not be read.');
            return;
        }

        // Six faces x nine stickers, in net order
        state.stickers = data.faces.flatMap(face => face.colors);
        state.unsure = data.uncertain;
        state.warnings = data.warnings;

        openReview();
    } catch {
        showError('The server could not be reached. Is the app still running?');
    } finally {
        elements.recognise.disabled = false;
        updateUploadStatus();
    }
}

/* Review the cube */

function buildCubeNet() {
    FACE_KEYS.forEach((key, face) => {
        const [row, column] = FACE_PLACEMENT[key];

        const wrapper = document.createElement('div');
        wrapper.className = 'face';
        wrapper.style.gridRow = row;
        wrapper.style.gridColumn = column;

        wrapper.innerHTML = `
            <div class="face-head">
                <span class="face-name">${FACE_NAMES[key]}</span>
                <button class="rotate" title="Rotate this face clockwise" data-face="${face}">⟳</button>
            </div>
            <div class="grid"></div>
        `;

        const grid = wrapper.querySelector('.grid');

        for (let index = 0; index < 9; index++) {
            const cell = document.createElement('div');
            cell.className = 'cell';
            cell.dataset.index = face * 9 + index;
            cell.addEventListener('click', () => paintSticker(Number(cell.dataset.index)));
            grid.appendChild(cell);
        }

        wrapper.querySelector('.rotate').addEventListener('click', () => rotateFace(face));
        elements.cubeNet.appendChild(wrapper);
    });
}

function buildPalette() {
    for (const colour of COLOURS) {
        const swatch = document.createElement('button');
        swatch.className = 'swatch';
        swatch.dataset.colour = colour;
        swatch.innerHTML = `<i class="c-${colour}"></i>${colour}`;
        swatch.addEventListener('click', () => selectColour(colour));
        elements.palette.appendChild(swatch);
    }

    selectColour('white');
}

function selectColour(colour) {
    state.selectedColour = colour;

    for (const swatch of elements.palette.children) {
        swatch.classList.toggle('selected', swatch.dataset.colour === colour);
    }
}

function paintSticker(index) {
    state.stickers[index] = state.selectedColour;

    // The sticker was just corrected by hand, so it is no longer unsure
    state.unsure = state.unsure.filter(unsure => unsure !== index);

    drawStickers();
    scheduleValidation();
}

// Turns the nine stickers of one face a quarter turn clockwise
function rotateFace(face) {
    const start = face * 9;
    const old = state.stickers.slice(start, start + 9);

    // new[0] = old[6], new[1] = old[3], ... (the corner that was bottom-left is now top-left)
    const rotation = [6, 3, 0, 7, 4, 1, 8, 5, 2];

    for (let index = 0; index < 9; index++) {
        state.stickers[start + index] = old[rotation[index]];
    }

    // Rotation keeps the colours, so the unsure marks move with the stickers
    const moved = state.unsure
        .filter(index => index >= start && index < start + 9)
        .map(index => start + rotation.indexOf(index - start));

    state.unsure = state.unsure.filter(index => index < start || index >= start + 9).concat(moved);

    drawStickers();
    scheduleValidation();
}

function drawStickers(flagged = []) {
    for (const cell of elements.cubeNet.querySelectorAll('.cell')) {
        const index = Number(cell.dataset.index);
        const colour = state.stickers[index];

        cell.className = 'cell';
        cell.textContent = '';

        // A sticker can be unpainted while the cube is being entered by hand
        if (colour === null) {
            cell.classList.add('unknown');
            cell.textContent = '?';
        } else {
            cell.classList.add(`c-${colour}`);
        }

        if (state.unsure.includes(index)) cell.classList.add('unsure');
        if (flagged.includes(index)) cell.classList.add('flagged');
    }

    // Dim everything that is not in question, so the flagged stickers stand out
    elements.cubeNet.classList.toggle('has-flags', flagged.length > 0);

    drawCounts();
}

function drawCounts() {
    elements.counts.innerHTML = '';

    for (const colour of COLOURS) {
        const count = state.stickers.filter(sticker => sticker === colour).length;

        const chip = document.createElement('div');
        chip.className = 'count';
        if (count === 9) chip.classList.add('good');
        else chip.classList.add('bad');

        chip.innerHTML = `<i class="c-${colour}"></i>${colour} ${count}/9`;
        elements.counts.appendChild(chip);
    }

    // Manual entry starts empty, so the user can see how much is still left
    const unpainted = state.stickers.filter(sticker => sticker === null).length;

    if (unpainted > 0) {
        const chip = document.createElement('div');
        chip.className = 'count bad';
        chip.textContent = `${unpainted} still to paint`;
        elements.counts.appendChild(chip);
    }
}

let validationTimer;

function scheduleValidation() {
    clearTimeout(validationTimer);
    validationTimer = setTimeout(validateCube, 220);
}

async function validateCube() {
    // The API only knows the six real colours, so the cube can only be checked
    // once every sticker of a hand-entered cube has been painted
    if (state.stickers.some(sticker => sticker === null)) {
        elements.issues.innerHTML = '';
        elements.issues.appendChild(note(
            'Paint all 54 stickers, starting with the six centres, to check the cube.', 'Manual entry'));

        elements.solve.disabled = true;
        elements.solve.title = 'Paint every sticker first';
        drawStickers();
        return;
    }

    try {
        const response = await fetch('/api/cube/validate', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ stickers: state.stickers })
        });

        const data = await response.json();

        if (!response.ok) {
            showError(data.message ?? 'The cube could not be checked.');
            return;
        }

        drawIssues(data.issues);
        elements.solve.disabled = !data.valid;
        elements.solve.title = data.valid ? '' : 'Fix the problems first';
    } catch {
        showError('The server could not be reached. Is the app still running?');
    }
}

function drawIssues(issues) {
    elements.issues.innerHTML = '';

    // Notes from the colour recognition come first: they are advice, not errors
    for (const warning of state.warnings) {
        elements.issues.appendChild(note(warning, 'Photo check'));
    }

    if (issues.length === 0) {
        elements.issues.appendChild(note('Nothing looks wrong. Every colour appears nine times and the cube is solvable.', 'Ready'));
        drawStickers();
        return;
    }

    const flagged = [];

    for (const issue of issues) {
        const box = document.createElement('div');
        box.className = 'issue';

        // Highlight the stickers the server points at
        if (issue.stickers.length > 0) {
            const label = document.createElement('small');
            label.textContent = `${issue.stickers.length} sticker${issue.stickers.length === 1 ? '' : 's'} highlighted`;
            box.appendChild(label);
            flagged.push(...issue.stickers);
        }

        box.appendChild(document.createTextNode(issue.message));

        // A face that was photographed at the wrong angle can be fixed in one click
        if (issue.code === 'rotated' && issue.face >= 0 && issue.turns > 0) {
            box.classList.add('rotated');

            const fix = document.createElement('button');
            fix.className = 'primary small issue-fix';
            fix.textContent = `Turn the ${FACE_NAMES[FACE_KEYS[issue.face]]} face ${turnWords(issue.turns)}`;
            fix.addEventListener('click', () => {
                for (let turn = 0; turn < issue.turns; turn++) rotateFace(issue.face);
            });

            box.appendChild(fix);
        }

        elements.issues.appendChild(box);
    }

    drawStickers(flagged);
}

function turnWords(turns) {
    if (turns === 2) return 'half a turn ⟳⟳';
    if (turns === 3) return 'a quarter turn back ⟲';
    return 'a quarter turn ⟳';
}

function note(text, label) {
    const box = document.createElement('div');
    box.className = 'issue ok';

    const tag = document.createElement('small');
    tag.textContent = label;

    box.appendChild(tag);
    box.appendChild(document.createTextNode(text));

    return box;
}

function openReview() {
    // The net is always 54 cells, even when a photo is missing
    if (state.stickers.length !== 54) state.stickers = blankStickers();

    drawStickers();
    showView('review');
    validateCube();
}

// Manual entry starts with every sticker unpainted, because the stickers of a real
// scrambled cube are not the stickers of a solved one
function blankStickers() {
    return new Array(54).fill(null);
}

/* Solving */

async function solveCube() {
    elements.solve.disabled = true;

    try {
        const response = await fetch('/api/cube/solve', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ stickers: state.stickers })
        });

        const data = await response.json();

        if (!response.ok) {
            showError(data.message ?? 'The cube could not be solved.');

            // A rejected cube usually comes with the stickers the server objects to
            // Without any issues the message above is the whole story
            if (data.issues && data.issues.length > 0) drawIssues(data.issues);
            return;
        }

        state.solution = data;
        drawSolution(data);
        showView('solution');
    } catch {
        showError('The server could not be reached. Is the app still running?');
    } finally {
        elements.solve.disabled = false;
    }
}

function drawSolution(solution) {
    const total = solution.totalMoves;

    elements.summary.textContent = total === 0
        ? 'This cube is already solved.'
        : `${total} moves in ${solution.stages.length} stages. Play them on the cube, or click a card to jump to that move.`;

    // Small reminder of which letter is which face
    elements.legend.innerHTML = '';
    FACE_KEYS.forEach((key, face) => {
        const item = document.createElement('span');
        item.innerHTML = `<i class="c-${CENTRE_COLOURS[face]}"></i>${key[0].toUpperCase()} · ${FACE_NAMES[key]} (${CENTRE_COLOURS[face]})`;
        elements.legend.appendChild(item);
    });

    elements.stages.innerHTML = '';

    let index = 0;

    for (const stage of solution.stages) {
        if (stage.moves.length === 0) continue;

        const section = document.createElement('section');
        section.className = 'stage';

        section.innerHTML = `
            <div class="stage-head">
                <h3>${stage.title}</h3>
                <span class="count-moves">${stage.moves.length} move${stage.moves.length === 1 ? '' : 's'}</span>
            </div>
            <p class="stage-hint">${stage.hint}</p>
        `;

        const grid = document.createElement('div');
        grid.className = 'movegrid';

        for (const move of stage.moves) {
            grid.appendChild(buildMoveCard(move, index));
            index++;
        }

        section.appendChild(grid);
        elements.stages.appendChild(section);
    }

    // The cube is built from the same move list, so a card click knows its move
    buildScene(solution);

    if (total === 0) {
        const done = document.createElement('div');
        done.className = 'done-note';
        done.textContent = 'The cube is already solved, so there is nothing to do.';
        elements.stages.appendChild(done);
        return;
    }

    const done = document.createElement('div');
    done.className = 'done-note';
    done.textContent = 'Done. The cube is solved.';
    elements.stages.appendChild(done);
}

function buildMoveCard(move, index) {
    // "Right face" -> the colour of the Right face
    const colour = move.face === 'Middle slice'
        ? 'slice'
        : CENTRE_COLOURS[FACE_KEYS.findIndex(key => `${FACE_NAMES[key]} face` === move.face)];

    const card = document.createElement('div');
    card.className = 'move';
    card.dataset.step = index;
    card.tabIndex = 0;
    card.setAttribute('role', 'button');
    card.title = `Jump the cube to ${move.notation}`;

    // The notation and the words come first, the small arrow sits at the bottom
    card.innerHTML = `
        <div class="notation">${move.notation}</div>
        <div class="desc">${move.face}${move.face === 'Middle slice' ? '' : ' · ' + move.colour}<br>${move.direction}</div>
        ${arrowSvg(colour, move.direction, move.quarterTurns)}
    `;

    card.addEventListener('click', () => goToStep(cube.cardEnd[index]));
    card.addEventListener('keydown', event => {
        if (event.key === 'Enter' || event.key === ' ') {
            event.preventDefault();
            goToStep(cube.cardEnd[index]);
        }
    });

    return card;
}

/* Move arrows */

// A square in the colour of the turned face, with an arrow showing the direction
// The arrow is drawn for a clockwise turn and mirrored for a counter-clockwise one
function arrowSvg(colour, direction, quarterTurns) {
    const hex = HEX[colour] ?? HEX.slice;
    const dark = colour === 'white' || colour === 'yellow' || colour === 'slice';
    const ink = dark ? 'rgba(10, 14, 20, 0.72)' : 'rgba(255, 255, 255, 0.95)';

    const radius = 31;
    const startDegrees = 205;
    const endDegrees = 325;

    const start = polar(50, 50, radius, startDegrees);
    const end = polar(50, 50, radius, endDegrees);

    const arc = `M ${round(start.x)} ${round(start.y)} A ${radius} ${radius} 0 0 1 ${round(end.x)} ${round(end.y)}`;

    let heads = arrowHead(end, endDegrees);

    // A half turn keeps going, so it gets a second arrow head in the middle of the arc
    if (quarterTurns === 2) heads += ' ' + arrowHead(polar(50, 50, radius, 265), 265);

    // A counter-clockwise turn is the same arc seen from the other side, so it is
    // mirrored. The middle slice is described as moving up or down, and "up" is the
    // mirror image of "down"
    const mirrored = direction === 'counter-clockwise' || direction === 'upwards';
    const mirror = mirrored ? ' transform="translate(100 0) scale(-1 1)"' : '';

    return `
        <svg viewBox="0 0 100 100" role="img" aria-label="Turn ${direction}">
            <rect x="5" y="5" width="90" height="90" rx="14" fill="${hex}" stroke="rgba(0, 0, 0, 0.45)" stroke-width="2"/>
            <g${mirror}>
                <path d="${arc}" fill="none" stroke="${ink}" stroke-width="7" stroke-linecap="round"/>
                <path d="${heads}" fill="${ink}"/>
            </g>
        </svg>
    `;
}

function polar(centreX, centreY, radius, degrees) {
    const radians = degrees * Math.PI / 180;

    return {
        x: centreX + radius * Math.cos(radians),
        y: centreY + radius * Math.sin(radians)
    };
}

// Triangle pointing along the clockwise tangent of the circle at this point
function arrowHead(point, degrees) {
    const radians = degrees * Math.PI / 180;

    const tangent = { x: -Math.sin(radians), y: Math.cos(radians) };
    const normal = { x: -tangent.y, y: tangent.x };

    const tip = { x: point.x + tangent.x * 12, y: point.y + tangent.y * 12 };
    const base = { x: point.x - tangent.x * 3, y: point.y - tangent.y * 3 };

    const left = { x: base.x + normal.x * 8, y: base.y + normal.y * 8 };
    const right = { x: base.x - normal.x * 8, y: base.y - normal.y * 8 };

    return `M ${round(tip.x)} ${round(tip.y)} L ${round(left.x)} ${round(left.y)} L ${round(right.x)} ${round(right.y)} Z`;
}

function round(value) {
    return Math.round(value * 10) / 10;
}

/* 3d cube */

const CUBIE_STEP = 54;   // 52 px cubie plus a 2 px gap
const MOVE_MS = 760;     // one quarter turn at 1x
const PAUSE_MS = 260;    // rest between two steps at 1x, so each turn reads on its own

const DIRECTIONS = ['up', 'down', 'front', 'back', 'left', 'right'];

// One clockwise quarter turn seen from outside the face, written as the CSS
// rotation that produces it, plus the test that picks the cubies of the layer
// A prime turn is the negative of this angle, a double turn is twice it
const TURNS = {
    U: { axis: 'y', degrees: -90, layer: point => point.y === 1 },
    D: { axis: 'y', degrees: 90, layer: point => point.y === -1 },
    R: { axis: 'x', degrees: 90, layer: point => point.x === 1 },
    L: { axis: 'x', degrees: -90, layer: point => point.x === -1 },
    F: { axis: 'z', degrees: 90, layer: point => point.z === 1 },
    B: { axis: 'z', degrees: -90, layer: point => point.z === -1 },
    M: { axis: 'x', degrees: -90, layer: point => point.x === 0 }
};

const cube = {
    cubies: [],     // 27 slots: { x, y, z, element, faces }
    moves: [],      // animation steps: { move, stage, turn, card, part, parts }
    cardEnd: [],    // card index -> the step at which that move is complete
    cardCount: 0,   // number of moves in the solution (a double turn counts once)
    states: [],     // states[0] is the start, states[n] is after n steps
    step: 0,        // how many steps are on the screen
    busy: false,    // an animation is running
    playing: false,
    timer: null,
    yaw: -32,
    pitch: -24
};

// Where a sticker sits, given the position and the side of the cubie. These are
// the inverse of the net layout: UP 0-8, RIGHT 9-17, FRONT 18-26, DOWN 27-35,
// LEFT 36-44, BACK 45-53
function stickerIndex(direction, x, y, z) {
    if (direction === 'up' && y === 1) return (z + 1) * 3 + (x + 1);
    if (direction === 'right' && x === 1) return 9 + (1 - y) * 3 + (1 - z);
    if (direction === 'front' && z === 1) return 18 + (1 - y) * 3 + (x + 1);
    if (direction === 'down' && y === -1) return 27 + (1 - z) * 3 + (x + 1);
    if (direction === 'left' && x === -1) return 36 + (1 - y) * 3 + (z + 1);
    if (direction === 'back' && z === -1) return 45 + (1 - y) * 3 + (1 - x);

    return null;
}

function positionTransform(cubie) {
    return `translate3d(${cubie.x * CUBIE_STEP}px, ${-cubie.y * CUBIE_STEP}px, ${cubie.z * CUBIE_STEP}px)`;
}

// The rotation happens around the centre of the scene, before the translation,
// so the whole layer swings around the cube while every cubie keeps its place
function rotationTransform(cubie, axis, degrees) {
    return `rotate${axis.toUpperCase()}(${degrees}deg) ${positionTransform(cubie)}`;
}

function sceneTransform() {
    return `rotateX(${cube.pitch}deg) rotateY(${cube.yaw}deg)`;
}

function buildScene(solution) {
    cube.cubies = [];
    cube.moves = [];
    cube.cardEnd = [];
    cube.cardCount = 0;
    cube.states = [solution.startState ?? state.stickers];
    cube.step = 0;
    cube.busy = false;
    stopPlayback();

    // One flat list of animation steps, so step n always knows its state and its move
    // A double turn such as D2 is played as two separate quarter turns (D, then D
    // again), because one long 180° swing is hard to follow
    for (const stage of solution.stages) {
        for (const move of stage.moves) {
            const card = cube.cardCount++;

            if (move.quarterTurns === 2 && move.stateHalfway) {
                const single = move.notation[0];

                cube.moves.push({ move, stage: stage.title, turn: single, card, part: 1, parts: 2 });
                cube.states.push(move.stateHalfway);

                cube.moves.push({ move, stage: stage.title, turn: single, card, part: 2, parts: 2 });
                cube.states.push(move.stateAfter);
            } else {
                cube.moves.push({ move, stage: stage.title, turn: move.notation, card, part: 1, parts: 1 });
                cube.states.push(move.stateAfter);
            }

            cube.cardEnd.push(cube.moves.length);
        }
    }

    elements.cubeScene.innerHTML = '';

    for (let x = -1; x <= 1; x++) {
        for (let y = -1; y <= 1; y++) {
            for (let z = -1; z <= 1; z++) {
                cube.cubies.push(createCubie(x, y, z));
            }
        }
    }

    elements.cubeScene.style.transform = sceneTransform();
    paintScene(cube.states[0]);
    updatePlayback();
}

function createCubie(x, y, z, scene = elements.cubeScene) {
    const element = document.createElement('div');
    element.className = 'cubie';
    element.style.transform = positionTransform({ x, y, z });

    const faces = {};

    for (const direction of DIRECTIONS) {
        const face = document.createElement('div');
        face.className = `cubie-face dir-${direction} inner`;
        element.appendChild(face);
        faces[direction] = face;
    }

    scene.appendChild(element);

    return { x, y, z, element, faces };
}

// Paints every cubie from a 54 sticker state. A cubie is only a slot: it shows
// the colours of the position it stands on, which is what the server state says
function paintScene(stickers) {
    if (!stickers) return;

    for (const cubie of cube.cubies) {
        for (const direction of DIRECTIONS) {
            const face = cubie.faces[direction];
            const index = stickerIndex(direction, cubie.x, cubie.y, cubie.z);

            face.className = `cubie-face dir-${direction}`
                + (index === null ? ' inner' : ` c-${stickers[index]}`);
        }
    }
}

// Rotates a position the same way the CSS rotation turns the cubie. CSS has y
// pointing down, so the maths happens in CSS space and is flipped back after
function rotatePoint(point, axis, degrees) {
    const radians = degrees * Math.PI / 180;
    const cos = Math.cos(radians);
    const sin = Math.sin(radians);
    const down = -point.y;

    if (axis === 'x') {
        return {
            x: point.x,
            y: -(down * cos - point.z * sin),
            z: down * sin + point.z * cos
        };
    }

    if (axis === 'y') {
        return {
            x: point.x * cos + point.z * sin,
            y: point.y,
            z: -point.x * sin + point.z * cos
        };
    }

    return {
        x: point.x * cos - down * sin,
        y: -(point.x * sin + down * cos),
        z: point.z
    };
}

async function animateMove(index, reverse = false) {
    const entry = cube.moves[index];
    if (!entry || cube.busy) return;

    const turn = TURNS[entry.turn[0]];
    const turns = entry.turn.includes('2') ? 2 : 1;
    const sign = entry.turn.includes("'") ? -1 : 1;

    let degrees = turn.degrees * turns * sign;
    if (reverse) degrees = -degrees;

    const target = reverse ? cube.states[index] : cube.states[index + 1];
    const duration = moveDuration();
    const moving = cube.cubies.filter(turn.layer);

    if (moving.length === 0) return;

    cube.busy = true;

    for (const cubie of moving) {
        cubie.element.style.transition = `transform ${duration}ms cubic-bezier(0.4, 0, 0.2, 1)`;
        cubie.element.style.transform = rotationTransform(cubie, turn.axis, degrees);
    }

    await transitionEnd(moving[0].element, duration);

    // Bake the turn into the logical positions and snap back to the grid. The
    // server state that follows is the truth, so the colours are painted from it
    // Rounded, because cos(90°) is 6e-17 in floating point and not exactly 0,
    // and the layer tests and sticker lookups compare whole numbers
    for (const cubie of moving) {
        const moved = rotatePoint(cubie, turn.axis, degrees);
        cubie.x = Math.round(moved.x);
        cubie.y = Math.round(moved.y);
        cubie.z = Math.round(moved.z);

        cubie.element.style.transition = 'none';
        cubie.element.style.transform = positionTransform(cubie);
    }

    // Make the browser apply the snap before the colours change
    void elements.cubeScene.offsetHeight;

    cube.step = reverse ? index : index + 1;
    paintScene(target);
    updatePlayback();

    cube.busy = false;
}

// Resolves when the transform transition ends, or after the duration when the
// browser skips the event (a hidden tab, for example)
function transitionEnd(element, duration) {
    return new Promise(resolve => {
        let finished = false;

        const finish = () => {
            if (finished) return;
            finished = true;
            element.removeEventListener('transitionend', onEnd);
            resolve();
        };

        const onEnd = event => {
            if (event.target === element && event.propertyName === 'transform') finish();
        };

        element.addEventListener('transitionend', onEnd);
        setTimeout(finish, duration + 150);
    });
}

function moveDuration() {
    const speed = Number(elements.cubeSpeed.value) || 1;
    return Math.max(110, Math.round(MOVE_MS / speed));
}

// The second half of a double turn waits a little longer, so the two turns are
// clearly two separate turns
function pauseAfter(step) {
    const speed = Number(elements.cubeSpeed.value) || 1;
    const entry = cube.moves[step - 1];
    const factor = entry && entry.part < entry.parts ? 1.8 : 1;

    return Math.round(PAUSE_MS * factor / speed);
}

function stopPlayback() {
    cube.playing = false;
    clearTimeout(cube.timer);
    cube.timer = null;

    elements.cubePlay.textContent = 'Play';
}

function togglePlay() {
    if (cube.playing) {
        stopPlayback();
        return;
    }

    if (cube.moves.length === 0) return;

    // Playing a finished solution starts it again from the beginning
    if (cube.step >= cube.moves.length) goToStep(0);

    cube.playing = true;
    elements.cubePlay.textContent = 'Pause';
    playNext();
}

async function playNext() {
    if (!cube.playing) return;

    // Play can be pressed while a single move is still animating
    if (cube.busy) {
        cube.timer = setTimeout(playNext, 80);
        return;
    }

    if (cube.step >= cube.moves.length) {
        stopPlayback();
        return;
    }

    await animateMove(cube.step);

    if (cube.playing) cube.timer = setTimeout(playNext, pauseAfter(cube.step));
}

function nextMove() {
    stopPlayback();
    if (!cube.busy && cube.step < cube.moves.length) animateMove(cube.step);
}

function previousMove() {
    stopPlayback();
    if (!cube.busy && cube.step > 0) animateMove(cube.step - 1, true);
}

// Jumps without animating, which is what clicking a card does
function goToStep(target) {
    stopPlayback();

    if (cube.busy) return;

    cube.step = Math.max(0, Math.min(cube.moves.length, target));

    for (const cubie of cube.cubies) {
        cubie.element.style.transition = 'none';
        cubie.element.style.transform = positionTransform(cubie);
    }

    paintScene(cube.states[cube.step]);
    updatePlayback();
}

function updatePlayback() {
    const total = cube.moves.length;

    elements.cubePrev.disabled = cube.step === 0;
    elements.cubeNext.disabled = cube.step === total;
    elements.cubePlay.disabled = total === 0;

    if (total === 0) {
        elements.cubeCaption.textContent = 'This cube is already solved.';
    } else if (cube.step === 0) {
        elements.cubeCaption.textContent = `Start: the cube as you entered it. ${cube.cardCount} move${cube.cardCount === 1 ? '' : 's'} to go.`;
    } else if (cube.step === total) {
        elements.cubeCaption.textContent = 'Done. The cube is solved.';
    } else {
        const entry = cube.moves[cube.step - 1];
        const face = entry.move.face.toLowerCase();
        const where = `Move ${entry.card + 1} of ${cube.cardCount}`;

        if (entry.parts === 2) {
            // A double turn is two quarter turns in the same direction
            const direction = entry.move.face === 'Middle slice' ? 'downwards' : 'clockwise';
            elements.cubeCaption.textContent = entry.part === 1
                ? `${where}: ${entry.move.notation} — ${face}, turn 1 of 2 (${direction}). Turn it once more.`
                : `${where}: ${entry.move.notation} — ${face}, turn 2 of 2 (${direction}). Half turn done.`;
        } else {
            elements.cubeCaption.textContent = `${where}: ${entry.move.notation} — ${face}, ${entry.move.direction}.`;
        }
    }

    // Mark the card of the move that is currently on the cube
    const activeCard = cube.step > 0 ? cube.moves[cube.step - 1].card : -1;

    for (const card of elements.stages.querySelectorAll('.move')) {
        card.classList.toggle('active', Number(card.dataset.step) === activeCard);
    }
}

/* Turn the view */

let orbit = null;

function startOrbit(event) {
    if (event.button !== 0) return;

    orbit = { x: event.clientX, y: event.clientY, yaw: cube.yaw, pitch: cube.pitch };
    elements.cubeViewport.setPointerCapture(event.pointerId);
    elements.cubeViewport.classList.add('dragging');
}

function moveOrbit(event) {
    if (!orbit) return;

    cube.yaw = orbit.yaw + (event.clientX - orbit.x) * 0.45;
    cube.pitch = clamp(orbit.pitch - (event.clientY - orbit.y) * 0.45, -85, 85);
    elements.cubeScene.style.transform = sceneTransform();
}

function endOrbit(event) {
    if (!orbit) return;

    orbit = null;
    elements.cubeViewport.classList.remove('dragging');

    if (elements.cubeViewport.hasPointerCapture(event.pointerId)) {
        elements.cubeViewport.releasePointerCapture(event.pointerId);
    }
}

function resetView() {
    cube.yaw = -32;
    cube.pitch = -24;
    elements.cubeScene.style.transform = sceneTransform();
}

/* How to hold the cube */

// The photo of a face is read as a 3 x 3 grid with sticker 0 in the top-left
// corner, so every face has one right way up. These steps show, on a solved cube,
// how to turn the cube from the start grip (white on top, green in front) so the
// face looks at the camera the right way up. The neighbours are the colours that
// must be on each side of the photo, taken from the same layout as stickerIndex
//
// turnY / turnX: how the whole cube is turned, written as CSS rotations
// (rotateY(-90deg) brings the right face to the front, rotateX(-90deg) the top)
const GUIDE_STEPS = [
    {
        key: 'front', turnY: 0, turnX: 0,
        title: 'Front: green',
        text: 'No turn needed. Hold the cube in the start grip: white on top, green facing the camera.',
        sides: { top: 'white', right: 'red', bottom: 'yellow', left: 'orange' }
    },
    {
        key: 'right', turnY: -90, turnX: 0,
        title: 'Right: red',
        text: 'Turn the whole cube a quarter turn to the left, so green moves to the left side and red faces the camera. White stays on top.',
        sides: { top: 'white', right: 'blue', bottom: 'yellow', left: 'green' }
    },
    {
        key: 'back', turnY: 180, turnX: 0,
        title: 'Back: blue',
        text: 'Turn the whole cube half a turn, so green is at the back and blue faces the camera. White stays on top.',
        sides: { top: 'white', right: 'orange', bottom: 'yellow', left: 'red' }
    },
    {
        key: 'left', turnY: 90, turnX: 0,
        title: 'Left: orange',
        text: 'From the start grip, turn the whole cube a quarter turn to the right, so green moves to the right side and orange faces the camera. White stays on top.',
        sides: { top: 'white', right: 'green', bottom: 'yellow', left: 'blue' }
    },
    {
        key: 'up', turnY: 0, turnX: -90,
        title: 'Up: white',
        text: 'From the start grip, tip the top of the cube towards the camera, so white faces the camera. Green ends up at the bottom of the photo, blue at the top.',
        sides: { top: 'blue', right: 'red', bottom: 'green', left: 'orange' }
    },
    {
        key: 'down', turnY: 0, turnX: 90,
        title: 'Down: yellow',
        text: 'From the start grip, tip the top of the cube away from the camera, so yellow faces the camera. Green ends up at the top of the photo, blue at the bottom.',
        sides: { top: 'green', right: 'red', bottom: 'blue', left: 'orange' }
    }
];

const GUIDE_TILT = 'rotateX(-16deg) rotateY(-24deg)';
const GUIDE_TURN_MS = 1600;

const guide = {
    index: 0,
    built: false,
    timers: []
};

function guideTransform(turnY, turnX) {
    // The view tilt comes first (outermost), so the cube always looks 3D, then the
    // cube itself is turned. The functions are always the same four, so the browser
    // can animate from one pose to another
    return `${GUIDE_TILT} rotateY(${turnY}deg) rotateX(${turnX}deg)`;
}

function buildGuide() {
    if (guide.built) return;
    guide.built = true;

    // A solved cube: every sticker has the colour of its face's centre
    const solved = CENTRE_COLOURS.flatMap(colour => new Array(9).fill(colour));

    for (let x = -1; x <= 1; x++) {
        for (let y = -1; y <= 1; y++) {
            for (let z = -1; z <= 1; z++) {
                const cubie = createCubie(x, y, z, elements.guideScene);

                for (const direction of DIRECTIONS) {
                    const index = stickerIndex(direction, x, y, z);
                    cubie.faces[direction].className = `cubie-face dir-${direction}`
                        + (index === null ? ' inner' : ` c-${solved[index]}`);
                }
            }
        }
    }

    GUIDE_STEPS.forEach((step, index) => {
        const tab = document.createElement('button');
        tab.className = 'guide-tab';
        tab.setAttribute('role', 'tab');
        tab.innerHTML = `<i class="c-${CENTRE_COLOURS[FACE_KEYS.indexOf(step.key)]}"></i>${FACE_NAMES[step.key]}`;
        tab.addEventListener('click', () => showGuideStep(index));
        elements.guideTabs.appendChild(tab);
    });
}

function openGuide(key = 'front') {
    buildGuide();
    elements.guideModal.hidden = false;
    showGuideStep(Math.max(0, GUIDE_STEPS.findIndex(step => step.key === key)));
}

function closeGuide() {
    for (const timer of guide.timers) clearTimeout(timer);
    guide.timers = [];
    elements.guideModal.hidden = true;
}

function showGuideStep(index) {
    guide.index = (index + GUIDE_STEPS.length) % GUIDE_STEPS.length;
    const step = GUIDE_STEPS[guide.index];

    for (const timer of guide.timers) clearTimeout(timer);
    guide.timers = [];

    [...elements.guideTabs.children].forEach((tab, tabIndex) => {
        tab.classList.toggle('selected', tabIndex === guide.index);
        tab.setAttribute('aria-selected', tabIndex === guide.index);
    });

    elements.guideStepTitle.textContent = `${guide.index + 1} of 6 · ${step.title}`;
    elements.guideStepText.textContent = step.text;
    drawGuidePhoto(step);

    // Every step starts from the start grip, then turns into place
    const scene = elements.guideScene;
    const viewport = scene.parentElement;

    scene.style.transition = 'none';
    scene.style.transform = guideTransform(0, 0);
    viewport.classList.remove('framed');
    void scene.offsetHeight;

    guide.timers.push(setTimeout(() => {
        scene.style.transition = `transform ${GUIDE_TURN_MS}ms cubic-bezier(0.45, 0, 0.2, 1)`;
        scene.style.transform = guideTransform(step.turnY, step.turnX);
    }, 700));

    guide.timers.push(setTimeout(() => viewport.classList.add('framed'), 700 + GUIDE_TURN_MS));

    elements.guideNext.textContent = guide.index === GUIDE_STEPS.length - 1 ? 'Start over ›' : 'Next ›';
}

// A small picture of the photo: the face in the middle, the colours of the
// neighbouring faces along each edge, so the user can check which way is up
function drawGuidePhoto(step) {
    const centre = CENTRE_COLOURS[FACE_KEYS.indexOf(step.key)];
    const cells = Array.from({ length: 9 }, (_, index) =>
        index === 4 ? `<span class="c-${centre}"></span>` : '<span class="any"></span>').join('');

    const side = position => `
        <div class="guide-edge ${position} c-${step.sides[position]}">
            <em>${step.sides[position]} side</em>
        </div>`;

    elements.guidePhoto.innerHTML = `
        ${side('top')}
        ${side('left')}
        <div class="guide-face">${cells}</div>
        ${side('right')}
        ${side('bottom')}
    `;
}

/* Crop a photo */

const CROP_MAX_SIZE = 900;   // pixels of the square that is sent to the server

const crop = {
    key: null,
    centreX: 0.5,   // 0..1 across the photo
    centreY: 0.5,   // 0..1 down the photo
    size: 0.82,     // 0..1 of the shorter side of the photo
    applyOnClose: true,  // a photo that was just picked must not be lost
    drag: null
};

function openCrop(key, applyOnClose = false) {
    const file = state.originals[key];
    if (!file) return;

    crop.key = key;
    crop.applyOnClose = applyOnClose;
    crop.centreX = 0.5;
    crop.centreY = 0.5;
    crop.size = 0.82;
    elements.cropSize.value = 82;

    elements.cropTitle.textContent = `Crop the ${FACE_NAMES[key].toLowerCase()} photo`;

    // A fresh object URL, so onload runs every time the modal is opened
    const url = URL.createObjectURL(file);
    elements.cropImage.onload = () => {
        URL.revokeObjectURL(url);
        elements.cropModal.hidden = false;
        placeCropBox();
    };
    elements.cropImage.onerror = () => {
        URL.revokeObjectURL(url);
        showError(`"${file.name}" could not be read as a photo.`);
    };
    elements.cropImage.src = url;
}

// Puts the square where the stored centre and size say, in display pixels
function placeCropBox() {
    const stage = elements.cropStage.getBoundingClientRect();
    const image = elements.cropImage.getBoundingClientRect();

    if (image.width === 0) return;

    const side = crop.size * Math.min(image.width, image.height);
    const half = side / 2;

    // Keep the whole square inside the photo
    const left = image.left - stage.left;
    const top = image.top - stage.top;

    const centreX = clamp(left + crop.centreX * image.width, left + half, left + image.width - half);
    const centreY = clamp(top + crop.centreY * image.height, top + half, top + image.height - half);

    // Store back the clamped values, so the cut matches the box on the screen
    crop.centreX = (centreX - left) / image.width;
    crop.centreY = (centreY - top) / image.height;

    elements.cropBox.style.width = `${side}px`;
    elements.cropBox.style.height = `${side}px`;
    elements.cropBox.style.left = `${centreX - half}px`;
    elements.cropBox.style.top = `${centreY - half}px`;
}

function startCropDrag(event) {
    if (event.button !== 0) return;

    const image = elements.cropImage.getBoundingClientRect();
    if (image.width === 0) return;

    event.preventDefault();

    // Clicking outside the square moves it there before the drag starts
    if (event.target !== elements.cropBox) {
        crop.centreX = (event.clientX - image.left) / image.width;
        crop.centreY = (event.clientY - image.top) / image.height;
        placeCropBox();
    }

    crop.drag = { x: event.clientX, y: event.clientY, centreX: crop.centreX, centreY: crop.centreY };
    elements.cropStage.setPointerCapture(event.pointerId);
}

function moveCropDrag(event) {
    if (!crop.drag) return;

    const image = elements.cropImage.getBoundingClientRect();
    if (image.width === 0) return;

    crop.centreX = crop.drag.centreX + (event.clientX - crop.drag.x) / image.width;
    crop.centreY = crop.drag.centreY + (event.clientY - crop.drag.y) / image.height;
    placeCropBox();
}

function endCropDrag(event) {
    if (!crop.drag) return;

    crop.drag = null;

    if (elements.cropStage.hasPointerCapture(event.pointerId)) {
        elements.cropStage.releasePointerCapture(event.pointerId);
    }
}

function closeCrop() {
    elements.cropModal.hidden = true;
    crop.drag = null;
    crop.key = null;
}

function useWholePhoto() {
    const key = crop.key;
    const file = state.originals[key];

    closeCrop();

    if (file) applyPhoto(key, file);
}

// Escape or a click on the dark backdrop. A photo that was just picked is kept
// as it is; a crop that is being redone is simply left alone
function dismissCrop() {
    const key = crop.key;
    const file = state.originals[key];
    const applyWhole = crop.applyOnClose && file;

    closeCrop();

    if (applyWhole) applyPhoto(key, file);
}

async function applyCrop() {
    const key = crop.key;
    if (!key) return;

    const file = await cutCrop(key);

    closeCrop();

    if (file) applyPhoto(key, file);
}

// Cuts the square out of the original photo and returns it as a JPEG file
function cutCrop(key) {
    const image = elements.cropImage;

    return new Promise(resolve => {
        const natural = Math.min(image.naturalWidth, image.naturalHeight);
        const side = crop.size * natural;

        // Centre in natural pixels, clamped so the square stays in the photo
        const left = clamp(crop.centreX * image.naturalWidth - side / 2, 0, image.naturalWidth - side);
        const top = clamp(crop.centreY * image.naturalHeight - side / 2, 0, image.naturalHeight - side);

        const output = Math.min(CROP_MAX_SIZE, Math.round(side));
        const canvas = document.createElement('canvas');
        canvas.width = output;
        canvas.height = output;

        canvas.getContext('2d').drawImage(image, left, top, side, side, 0, 0, output, output);

        canvas.toBlob(blob => {
            if (!blob) {
                resolve(null);
                return;
            }

            const name = state.originals[key].name.replace(/\.(jpe?g|png)$/i, '');
            resolve(new File([blob], `${name}-crop.jpg`, { type: 'image/jpeg' }));
        }, 'image/jpeg', 0.92);
    });
}

function clamp(value, min, max) {
    return Math.min(max, Math.max(min, value));
}

/* Start up */

function restart() {
    stopPlayback();

    for (const url of Object.values(state.previews)) URL.revokeObjectURL(url);

    state.originals = {};
    state.photos = {};
    state.previews = {};
    state.stickers = [];
    state.unsure = [];
    state.warnings = [];
    state.solution = null;

    cube.cubies = [];
    cube.moves = [];
    cube.states = [];
    cube.step = 0;
    cube.busy = false;

    elements.cubeScene.innerHTML = '';
    elements.cubeCaption.textContent = 'The cube is at the start.';
    elements.stages.innerHTML = '';
    elements.legend.innerHTML = '';

    resetView();
    closeCrop();

    for (const slot of elements.uploadNet.children) {
        slot.classList.remove('done');
        slot.querySelector('.slot-hint').hidden = false;
        slot.querySelector('.slot-badge').hidden = true;
        slot.querySelector('.slot-crop').hidden = true;
        slot.querySelector('.slot-preview')?.remove();
        slot.querySelector('input').value = '';
    }

    updateUploadStatus();
    showView('upload');
}

buildUploadSlots();
buildCubeNet();
buildPalette();

elements.recognise.addEventListener('click', recognisePhotos);

elements.manual.addEventListener('click', () => {
    state.stickers = blankStickers();
    state.unsure = [];
    state.warnings = [];
    openReview();
});

elements.solve.addEventListener('click', solveCube);
elements.backUpload.addEventListener('click', () => showView('upload'));
elements.restart.addEventListener('click', restart);

/* 3d cube controls */

elements.cubePrev.addEventListener('click', previousMove);
elements.cubePlay.addEventListener('click', togglePlay);
elements.cubeNext.addEventListener('click', nextMove);
elements.cubeResetView.addEventListener('click', resetView);

elements.cubeViewport.addEventListener('pointerdown', startOrbit);
elements.cubeViewport.addEventListener('pointermove', moveOrbit);
elements.cubeViewport.addEventListener('pointerup', endOrbit);
elements.cubeViewport.addEventListener('pointercancel', endOrbit);

/* Crop controls */

elements.cropStage.addEventListener('pointerdown', startCropDrag);
elements.cropStage.addEventListener('pointermove', moveCropDrag);
elements.cropStage.addEventListener('pointerup', endCropDrag);
elements.cropStage.addEventListener('pointercancel', endCropDrag);

elements.cropSize.addEventListener('input', () => {
    crop.size = Number(elements.cropSize.value) / 100;
    placeCropBox();
});

elements.cropApply.addEventListener('click', applyCrop);
elements.cropWhole.addEventListener('click', useWholePhoto);

// Closing the crop keeps the whole photo, which is also the fastest path
elements.cropModal.addEventListener('click', event => {
    if (event.target === elements.cropModal) dismissCrop();
});

/* Guide controls */

elements.openGuide.addEventListener('click', () => openGuide('front'));
elements.guidePrev.addEventListener('click', () => showGuideStep(guide.index - 1));
elements.guideNext.addEventListener('click', () => showGuideStep(guide.index + 1));
elements.guideReplay.addEventListener('click', () => showGuideStep(guide.index));
elements.guideClose.addEventListener('click', closeGuide);

elements.guideModal.addEventListener('click', event => {
    if (event.target === elements.guideModal) closeGuide();
});

document.addEventListener('keydown', event => {
    if (event.key === 'Escape' && !elements.cropModal.hidden) dismissCrop();
    else if (event.key === 'Escape' && !elements.guideModal.hidden) closeGuide();

    if (elements.guideModal.hidden) return;
    if (event.key === 'ArrowRight') showGuideStep(guide.index + 1);
    if (event.key === 'ArrowLeft') showGuideStep(guide.index - 1);
});

window.addEventListener('resize', () => {
    if (!elements.cropModal.hidden) placeCropBox();
});
