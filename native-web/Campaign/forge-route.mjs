// Local Chromium route from the campaign's prior King’s Pass and Dirtmouth evidence.
// Both profiles begin fresh. Only the candidate exercises injected save faults.
const mode = process.argv[2];
if (mode !== "comparison" && mode !== "functional")
  throw new Error("Usage: node forge-route.mjs <comparison|functional>");

const key = (name, vk, hold, wait = 0, code) => ({ key: name, vk, hold, wait, ...(code && { code }) });
const left = (hold, wait) => key("ArrowLeft", 37, hold, wait);
const right = (hold, wait) => key("ArrowRight", 39, hold, wait);
const up = (hold, wait) => key("ArrowUp", 38, hold, wait);
const jump = (hold, wait) => key("z", 90, hold, wait, "KeyZ");
const slot = "user2.dat";
const toProfile = [
  { expectScenes: ["Pre_Menu_Intro", "Menu_Title"], seconds: 90 },
  { wait: 8000 },
  { click: [630, 380], wait: 2500 },
  { click: [430, 305], wait: 2500 },
];
const steps = [
  { expectScenes: ["Pre_Menu_Intro"], seconds: 30, wait: 1200 },
  { wait: 1800, click: [630, 125] },
  { wait: 1600, click: [704, 326] },
  ...toProfile,
  { click: [630, 493], wait: 2400 },
  { click: [630, 491], wait: 2000 },
  { expectScenes: ["Opening_Sequence", "Knight_Pickup", "Tutorial_01"], seconds: 105 },
  { wait: 3800, sampleFrames: 4000, capture: 2 },
  { diagnosticScene: "Crossroads_01", seconds: 60, wait: 3400, capture: 3 },
  up(800, 3800), up(830, 3200),
  { expectScenes: ["Crossroads_01", "Town"], seconds: 30, sampleFrames: 4000, capture: 5 },
];

if (mode === "functional") {
  steps.push(
    { keys: [left(0), jump(0)], hold: 260 },
    { keys: [left(0), key("c", 67, 0, 0, "KeyC")], hold: 147, wait: 1130 },
    left(1150, 630), { keys: [left(0), jump(0)], hold: 650, wait: 550 },
    { keys: [left(0), jump(0)], hold: 520, wait: 650 },
    left(1340, 600), left(1370, 620), left(1150, 770), left(1040, 580), left(175, 180),
    { capture: 7 }, up(320, 5400), { capture: 8, saveSnapshot: { slot, label: "bench" } },
    jump(180, 1100), { armSaveFault: { slot, mode: "write" } }, up(320, 5000),
    { saveSnapshot: { slot, label: "write failure", expectUnchangedFrom: "bench", expectFault: true } },
    jump(180, 1100), { armSaveFault: { slot, mode: "abort" } }, up(320, 5000),
    { saveSnapshot: { slot, label: "abort", expectUnchangedFrom: "bench", expectFault: true } },
    jump(180, 1100), up(320, 5000), { saveSnapshot: { slot, label: "retry" } },
    { reload: true }, ...toProfile,
    { expectScenes: ["Town"], seconds: 75, wait: 3500, capture: 10,
      saveSnapshot: { slot, label: "reloaded", expectUnchangedFrom: "retry" } },
    jump(180, 650), key("F2", 113, 150, 720),
    ...Array.from({ length: 6 }, () => right(130, 230)),
    key("F2", 113, 150, 500),
    ...Array.from({ length: 6 }, () => key("F9", 120, 130, 200)),
    { capture: 20 },
    right(5280, 630), right(3200, 3900),
    { expectScenes: ["Town", "Crossroads_01"], seconds: 30 },
    { ...key("x", 88, 500, 260, "KeyX"), captureHeld: 21 },
    right(570, 13500),
    { keys: [up(0), key("v", 86, 0, 0, "KeyV")], hold: 170, wait: 510, capture: 26 },
    { keys: [right(0), jump(0)], hold: 115, wait: 28 },
    { ...jump(67, 162), captureHeld: 27, capture: 28 },
    { keys: [up(0), key("v", 86, 0, 0, "KeyV")], hold: 110, wait: 480 },
    right(86, 120), jump(205, 22), { ...jump(54, 130), captureHeld: 29, capture: 30 },
  );
}
process.stdout.write(JSON.stringify(steps, null, 2) + "\n");
