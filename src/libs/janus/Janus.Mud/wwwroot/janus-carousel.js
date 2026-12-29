// Листает карусель горизонтальной прокруткой: тачпадом, наклоном колеса или колесом с клавишей Shift.

const STEP_DISTANCE = 40;
const LINE_HEIGHT = 20;
const GESTURE_PAUSE = 200;
const ARROW_SELECTOR = '.janus-carousel__arrow--';

/** Следит за прокруткой над каруселью. Возвращает объект с методом dispose, который это прекращает. */
export function start(root) {
    let distance = 0;
    let lastTime = 0;
    let isTurned = false;

    function onWheel(event) {
        // С клавишей Shift часть браузеров сообщает вертикальную прокрутку.
        const x = event.shiftKey && event.deltaX === 0 ? event.deltaY : event.deltaX;
        const y = event.shiftKey ? 0 : event.deltaY;
        const arrow = root.querySelector(ARROW_SELECTOR + (x < 0 ? 'previous' : 'next'));

        if (event.ctrlKey || arrow === null || Math.abs(x) <= Math.abs(y)) {
            return;
        }

        // Иначе браузер ушёл бы на предыдущую страницу, и введённое пропало бы.
        event.preventDefault();

        if (event.timeStamp - lastTime > GESTURE_PAUSE) {
            distance = 0;
            isTurned = false;
        }

        lastTime = event.timeStamp;
        distance += event.deltaMode === WheelEvent.DOM_DELTA_PIXEL ? x : x * LINE_HEIGHT;

        // Тачпад продолжает прокрутку по инерции, поэтому одно движение листает одну карточку.
        if (!isTurned && Math.abs(distance) >= STEP_DISTANCE) {
            isTurned = true;
            arrow.click();
        }
    }

    root.addEventListener('wheel', onWheel, { passive: false });

    return {
        dispose() {
            root.removeEventListener('wheel', onWheel);
        }
    };
}
