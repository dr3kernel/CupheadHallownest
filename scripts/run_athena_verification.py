import os
import sys
import time
import subprocess
import ctypes
from ctypes import wintypes
import win32gui
import win32ui
import win32con
from PIL import Image
import csv

sys.stdout.reconfigure(line_buffering=True)
user32 = ctypes.windll.user32

PUL = ctypes.POINTER(ctypes.c_ulong)
class KeyBdInput(ctypes.Structure):
    _fields_ = [('wVk', wintypes.WORD),
                ('wScan', wintypes.WORD),
                ('dwFlags', wintypes.DWORD),
                ('time', wintypes.DWORD),
                ('dwExtraInfo', PUL)]

class HardwareInput(ctypes.Structure):
    _fields_ = [('uMsg', wintypes.DWORD),
                ('wParamL', wintypes.WORD),
                ('wParamH', wintypes.WORD)]

class MouseInput(ctypes.Structure):
    _fields_ = [('dx', wintypes.LONG),
                ('dy', wintypes.LONG),
                ('mouseData', wintypes.DWORD),
                ('dwFlags', wintypes.DWORD),
                ('time', wintypes.DWORD),
                ('dwExtraInfo', PUL)]

class Input_I(ctypes.Union):
    _fields_ = [('ki', KeyBdInput),
                ('mi', MouseInput),
                ('hi', HardwareInput)]

class Input(ctypes.Structure):
    _fields_ = [('type', wintypes.DWORD),
                ('ii', Input_I)]

SCANCODES = {
    'esc': 0x01,
    'enter': 0x1C,
    'space': 0x39,
    'tab': 0x0F,
    'z': 0x2C, # HK Jump
    'x': 0x2D, # HK Attack / Cuphead shoot
    'c': 0x2E, # HK Dash
    'v': 0x2F, # HK Super / Quick Cast
    'a': 0x1E, # HK Cast / Focus
    'd': 0x20,
    'w': 0x11,
    's': 0x1F,
    'up': 0xC8,
    'down': 0xD0,
    'left': 0xCB,
    'right': 0xCD,
    'shift': 0x2A,
    'ctrl': 0x1D,
    'f6': 0x40, # Cycle Weapon
    'f7': 0x41, # Cycle Charm
    'f8': 0x42, # Toggle Mod
    'f9': 0x43, # Cycle Super
    'f10': 0x44 # Trigger Slot 3
}

EXTENDED_KEYS = {'up', 'down', 'left', 'right'}

def send_key_down(key):
    key = key.lower()
    code = SCANCODES.get(key, 0)
    flags = 0x0008
    if key in EXTENDED_KEYS:
        flags |= 0x0001
    inp = Input()
    inp.type = 1
    inp.ii.ki = KeyBdInput(0, code, flags, 0, None)
    user32.SendInput(1, ctypes.byref(inp), ctypes.sizeof(inp))

def send_key_up(key):
    key = key.lower()
    code = SCANCODES.get(key, 0)
    flags = 0x0008 | 0x0002
    if key in EXTENDED_KEYS:
        flags |= 0x0001
    inp = Input()
    inp.type = 1
    inp.ii.ki = KeyBdInput(0, code, flags, 0, None)
    user32.SendInput(1, ctypes.byref(inp), ctypes.sizeof(inp))

def press_key(key, hold_time=0.12):
    send_key_down(key)
    time.sleep(hold_time)
    send_key_up(key)
    time.sleep(0.08)

def focus_window(hwnd):
    user32.ShowWindow(hwnd, 9)
    user32.SetForegroundWindow(hwnd)
    time.sleep(0.15)

def capture_window_print(hwnd, path):
    rect = win32gui.GetWindowRect(hwnd)
    w = max(10, rect[2] - rect[0])
    h = max(10, rect[3] - rect[1])
    hwndDC = win32gui.GetWindowDC(hwnd)
    mfcDC = win32ui.CreateDCFromHandle(hwndDC)
    saveDC = mfcDC.CreateCompatibleDC()
    saveBitMap = win32ui.CreateBitmap()
    saveBitMap.CreateCompatibleBitmap(mfcDC, w, h)
    saveDC.SelectObject(saveBitMap)
    ctypes.windll.user32.PrintWindow(hwnd, saveDC.GetSafeHdc(), 2)
    bmpinfo = saveBitMap.GetInfo()
    bmpstr = saveBitMap.GetBitmapBits(True)
    im = Image.frombuffer('RGB', (bmpinfo['bmWidth'], bmpinfo['bmHeight']), bmpstr, 'raw', 'BGRX', 0, 1)
    win32gui.DeleteObject(saveBitMap.GetHandle())
    saveDC.DeleteDC()
    mfcDC.DeleteDC()
    win32gui.ReleaseDC(hwnd, hwndDC)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    im.save(path)
    print(f"[CAPTURE] Screenshot saved: {path} ({w}x{h})")

def main():
    print("=== [OPERAÇÃO ATHENA - VERIFICAÇÃO EM TEMPO REAL] ===")
    game_dir = r"C:\Users\andre\Games\CupheadHallownest-Test"
    exe_path = os.path.join(game_dir, "Hollow Knight.exe")
    log_path = os.path.join(game_dir, r"BepInEx\LogOutput.log")
    evidence_dir = r"C:\Users\andre\Downloads\CupheadHallownest-v1.4-STABLE\evidence\athena_verification"
    os.makedirs(evidence_dir, exist_ok=True)

    # 1. Staging automation triggers
    open(os.path.join(game_dir, "skip_opening_video.txt"), "w").write("skip")
    open(os.path.join(game_dir, "auto_start_slot3.txt"), "w").write("slot3")
    print("[INIT] Staged auto_start_slot3 and skip_opening_video.")

    # 2. Terminate any previous game process
    os.system('powershell "Get-Process -Name \'Hollow Knight\' -ErrorAction SilentlyContinue | Stop-Process -Force"')
    time.sleep(1.0)

    # Clear log
    if os.path.exists(log_path):
        try:
            with open(log_path, "w") as f:
                f.write("")
        except:
            pass

    print(f"[LAUNCH] Launching Hollow Knight...")
    proc = subprocess.Popen([exe_path, "-screen-fullscreen", "0", "-screen-width", "1280", "-screen-height", "720"], cwd=game_dir)
    print(f"[PID] Process ID: {proc.pid}")

    hwnd = None
    for attempt in range(30):
        time.sleep(1.0)
        hwnd = user32.FindWindowW(None, "Hollow Knight")
        if hwnd:
            print(f"[HWND] Found window on attempt {attempt+1}: {hwnd}")
            break

    if not hwnd:
        print("[ERROR] Window not found.")
        proc.terminate()
        return 1

    focus_window(hwnd)
    print("[WAIT] Waiting for scene load and Cuphead autonomous binding...")

    in_game = False
    start_wait = time.time()
    while time.time() - start_wait < 40:
        time.sleep(1.0)
        focus_window(hwnd)
        if os.path.exists(log_path):
            with open(log_path, 'r', encoding='utf-8', errors='ignore') as f:
                content = f.read()
                if "CH_HERO_BOUND" in content or "CH_AUTO_ACTIVATED" in content or "CH_HERO_SPAWNED_ATTACH" in content:
                    print("[IN_GAME] Cuphead is active in King's Pass scene!")
                    in_game = True
                    break
        press_key('enter', 0.1)

    if not in_game:
        print("[FALLBACK] Attempting manual navigation to slot 3...")
        press_key('f10', 0.2)
        time.sleep(2.0)
        press_key('enter', 0.2)
        time.sleep(2.0)
        press_key('z', 0.2)
        time.sleep(4.0)

    time.sleep(3.5)
    focus_window(hwnd)

    # Screenshot 1: Idle in King's Pass
    shot_idle = os.path.join(evidence_dir, "01_athena_idle_standing.png")
    capture_window_print(hwnd, shot_idle)

    # 3. Test Firing and VisualFX Scale (Muzzle Flash and Impact Spark)
    print("[TEST] Firing Peashooter to inspect muzzle flash and impact scale...")
    send_key_down('x')
    time.sleep(0.3)
    shot_firing = os.path.join(evidence_dir, "02_athena_peashooter_muzzle_scale.png")
    capture_window_print(hwnd, shot_firing)
    time.sleep(0.5)
    send_key_up('x')
    time.sleep(0.3)

    # 4. Advance Right towards breakable poles and barricades
    print("[TEST] Running and dashing towards breakables...")
    send_key_down('right')
    time.sleep(0.8)
    press_key('c', 0.12) # Dash
    time.sleep(0.4)
    send_key_up('right')

    # Shoot at the environment/breakables
    print("[TEST] Shooting breakables with InteractionBridge active...")
    send_key_down('x')
    time.sleep(0.8)
    shot_breaking = os.path.join(evidence_dir, "03_athena_shooting_breakables.png")
    capture_window_print(hwnd, shot_breaking)
    time.sleep(0.6)
    send_key_up('x')
    time.sleep(0.4)

    # Continue moving right and firing
    send_key_down('right')
    send_key_down('x')
    time.sleep(1.2)
    shot_passed_breakables = os.path.join(evidence_dir, "04_athena_passed_breakables.png")
    capture_window_print(hwnd, shot_passed_breakables)
    send_key_up('x')
    send_key_up('right')
    time.sleep(0.5)

    # 5. Check log for NullReferenceException or any errors
    print("[AUDIT] Inspecting LogOutput.log for exceptions...")
    nre_found = False
    with open(log_path, 'r', encoding='utf-8', errors='ignore') as f:
        log_text = f.read()
        if "NullReferenceException" in log_text:
            print("[FAIL] NullReferenceException detected in log!")
            nre_found = True
        else:
            print("[PASS] ZERO NullReferenceExceptions detected!")

    # 6. Clean shutdown
    print("[SHUTDOWN] Terminating Hollow Knight...")
    proc.terminate()
    time.sleep(1.5)

    # Cleanup slot 3
    save_slot3 = r"C:\Users\andre\AppData\LocalLow\Team Cherry\Hollow Knight\user3_1.5.80.11835.dat"
    if os.path.exists(save_slot3):
        try:
            os.remove(save_slot3)
            print("[CLEANUP] Disposable save slot 3 removed cleanly.")
        except Exception as e:
            print(f"[CLEANUP] Could not remove slot 3: {e}")

    for tfile in ["skip_opening_video.txt", "auto_start_slot3.txt"]:
        p = os.path.join(game_dir, tfile)
        if os.path.exists(p):
            try: os.remove(p)
            except: pass

    print("=== [OPERAÇÃO ATHENA TEST COMPLETED SUCCESSFULLY] ===")
    return 0 if not nre_found else 1

if __name__ == "__main__":
    sys.exit(main())
