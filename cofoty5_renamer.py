# -*- coding: utf-8 -*-
"""
Cofoty5 Renamer - 파일 이름 일괄 변경 도구

실행: python cofoty5_renamer.py   (콘솔창 없이: pythonw cofoty5_renamer.py)
파일 드래그&드롭은 Windows 기본 기능으로 동작합니다 (추가 설치 불필요).
"""
import os
import re
import shutil
import uuid

INVALID_CHARS = '<>:"/\\|?*'


# ----------------------------------------------------------------------------
# 이름 변환 로직 (GUI와 분리 - 테스트 가능)
#   각 함수는 새 파일명(str)을 반환하고, 적용할 수 없으면 None을 반환한다.
# ----------------------------------------------------------------------------
def split_name(name):
    """'abc.png' -> ('abc', '.png').  '.png' -> ('', '.png')"""
    i = name.rfind('.')
    if i < 0:
        return name, ''
    return name[:i], name[i:]


def strip_front(name, n):
    stem, ext = split_name(name)
    if n <= 0 or n >= len(stem):      # 이름이 통째로 사라지면 건너뜀
        return None
    return stem[n:] + ext


def strip_back(name, n):
    stem, ext = split_name(name)
    if n <= 0 or n >= len(stem):
        return None
    return stem[:-n] + ext


def replace_text(name, a, b):
    if not a or a not in name:
        return None
    return name.replace(a, b)


def add_prefix(name, s):
    return s + name if s else None


def add_suffix(name, s):
    if not s:
        return None
    stem, ext = split_name(name)
    return stem + s + ext


def clear_name(name):
    stem, ext = split_name(name)
    return ext


def digits_only(name):
    stem, ext = split_name(name)
    d = re.sub(r'\D', '', stem)
    return (d + ext) if d else None


def pad_digits(name, width):
    stem, ext = split_name(name)
    new = re.sub(r'\d+', lambda m: m.group().zfill(width), stem)
    return new + ext


def add_number(name, num, width, front=True):
    stem, ext = split_name(name)
    s = str(num).zfill(width)
    return (s + stem + ext) if front else (stem + s + ext)


def delete_ext(name):
    stem, ext = split_name(name)
    return stem if ext else None


def add_ext(name, ext):
    if not ext:
        return None
    if not ext.startswith('.'):
        ext = '.' + ext
    return name + ext


def change_ext(name, ext):
    if ext and not ext.startswith('.'):
        ext = '.' + ext
    stem, _ = split_name(name)
    return stem + ext


def natural_key(s):
    return [int(t) if t.isdigit() else t.lower() for t in re.split(r'(\d+)', s)]


# ----------------------------------------------------------------------------
# 목록 항목 / 실제 파일 변경
# ----------------------------------------------------------------------------
class Item:
    def __init__(self, path):
        path = os.path.abspath(path)
        self.dir, self.name = os.path.split(path)   # 디스크상의 현재 위치/이름
        self.orig_dir, self.orig_name = self.dir, self.name
        self.new_name = self.name
        self.new_dir = self.dir

    @property
    def src(self):
        return os.path.join(self.dir, self.name)

    @property
    def dst(self):
        return os.path.join(self.new_dir, self.new_name)

    @property
    def changed(self):
        return os.path.normcase(self.src) != os.path.normcase(self.dst) or self.name != self.new_name


def check_plan(items):
    """실제 변경 전 검사. 문제 목록(list[str])을 반환."""
    problems = []
    plan = [it for it in items if it.changed]
    seen = {}
    sources = {os.path.normcase(it.src) for it in plan}
    for it in plan:
        n = it.new_name
        if not n or n in ('.', '..') or n.startswith('.') and len(n) == len(split_name(n)[1]):
            problems.append('이름이 비어 있음: %s' % it.name)
            continue
        if any(c in n for c in INVALID_CHARS) or n != n.rstrip(' .'):
            problems.append('사용할 수 없는 이름: %s' % n)
            continue
        key = os.path.normcase(it.dst)
        if key in seen:
            problems.append('중복되는 새 이름: %s' % it.dst)
        seen[key] = it
        if os.path.exists(it.dst) and key not in sources:
            problems.append('이미 존재하는 파일: %s' % it.dst)
    return problems


def apply_rename(items):
    """2단계(임시 이름 경유)로 이름을 바꿔 순환/교환 충돌을 피한다. (성공 수, 오류 메시지|None)"""
    plan = [it for it in items if it.changed]
    done = []          # (item, temp_path)
    finished = []
    try:
        for it in plan:
            tmp = os.path.join(it.dir, '.__dn_%s' % uuid.uuid4().hex)
            os.rename(it.src, tmp)
            done.append((it, tmp))
        for it, tmp in done:
            os.makedirs(it.new_dir, exist_ok=True)
            shutil.move(tmp, it.dst)
            finished.append(it)
    except Exception as e:                      # 롤백(가능한 만큼)
        for it, tmp in done:
            if it in finished:
                try:
                    shutil.move(it.dst, it.src)
                except Exception:
                    pass
            elif os.path.exists(tmp):
                try:
                    os.rename(tmp, it.src)
                except Exception:
                    pass
        return 0, str(e)
    for it in plan:
        it.dir, it.name = it.new_dir, it.new_name
    return len(plan), None




# ----------------------------------------------------------------------------
# GUI  (Cofoty5 GIF-Maker와 동일한 테마 팔레트: 밝게 / 중간 / 어둡게)
# ----------------------------------------------------------------------------
THEMES = {
    'light': dict(bg='#eceef2', panel='#ffffff', panel2='#f5f6f8', line='#d7dae0', text='#1d2027',
                  muted='#6a7180', hover='#fff1ea', accent='#e2682a', accent2='#c9561c', err='#d63c3c',
                  list_bg='#ffffff', head_bg='#f1f2f5', sel='#fde2d2', grid='#e8eaee'),
    # 중간: 연한 청록회색 바탕 + 어두운 글자
    'mid': dict(bg='#c4d3d1', panel='#e3ecea', panel2='#d6e2e0', line='#9fb4b1', text='#1b2a29',
                muted='#4f6664', hover='#f1e4d8', accent='#d4602a', accent2='#b84f1f', err='#b3261e',
                list_bg='#e3ecea', head_bg='#d1deda', sel='#a9c9c4', grid='#c9d9d6'),
    # 어둡게: 부드러운 차콜 + 회백색 글자
    'dark': dict(bg='#2a2d33', panel='#33373e', panel2='#3c414a', line='#4d535e', text='#e8eaee',
                 muted='#a9afbb', hover='#4b525d', accent='#d9733f', accent2='#bf602f', err='#ff9b8f',
                 list_bg='#31353c', head_bg='#3c414a', sel='#4f5d70', grid='#40454e'),
}
T = dict(THEMES['light'])          # 기본 테마: 밝게
F = ('Malgun Gothic', 8)
FB = ('Malgun Gothic', 8, 'bold')
LINK = 'https://cft5.pages.dev/'

_KEEP = []   # ctypes 콜백이 GC로 사라지지 않게 보관


def hook_drop(widget, callback, parent=False):
    """Windows 네이티브 파일 드롭 (외부 라이브러리 불필요). 성공하면 True."""
    import sys
    if sys.platform != 'win32':
        return False
    try:
        import ctypes
        from ctypes import wintypes
        user32, shell32 = ctypes.windll.user32, ctypes.windll.shell32
        WNDPROC = ctypes.WINFUNCTYPE(ctypes.c_ssize_t, wintypes.HWND, ctypes.c_uint,
                                     wintypes.WPARAM, wintypes.LPARAM)
        user32.SetWindowLongPtrW.restype = ctypes.c_void_p
        user32.SetWindowLongPtrW.argtypes = [wintypes.HWND, ctypes.c_int, ctypes.c_void_p]
        user32.CallWindowProcW.restype = ctypes.c_ssize_t
        user32.CallWindowProcW.argtypes = [ctypes.c_void_p, wintypes.HWND, ctypes.c_uint,
                                           wintypes.WPARAM, wintypes.LPARAM]
        user32.GetParent.restype = wintypes.HWND
        user32.GetParent.argtypes = [wintypes.HWND]
        shell32.DragQueryFileW.argtypes = [wintypes.HANDLE, ctypes.c_uint, wintypes.LPWSTR, ctypes.c_uint]
        shell32.DragQueryFileW.restype = ctypes.c_uint
        shell32.DragFinish.argtypes = [wintypes.HANDLE]
        shell32.DragAcceptFiles.argtypes = [wintypes.HWND, wintypes.BOOL]
        widget.update_idletasks()
        hwnd = widget.winfo_id()
        if parent:
            hwnd = user32.GetParent(hwnd) or hwnd
        old = {}

        def proc(h, msg, wp, lp):
            if msg == 0x233:                      # WM_DROPFILES
                try:
                    n = shell32.DragQueryFileW(wp, 0xFFFFFFFF, None, 0)
                    files = []
                    for i in range(n):
                        ln = shell32.DragQueryFileW(wp, i, None, 0)
                        buf = ctypes.create_unicode_buffer(ln + 1)
                        shell32.DragQueryFileW(wp, i, buf, ln + 1)
                        files.append(buf.value)
                    shell32.DragFinish(wp)
                    widget.after(10, lambda: callback(files))
                except Exception:
                    pass
                return 0
            return user32.CallWindowProcW(old['p'], h, msg, wp, lp)

        cb = WNDPROC(proc)
        _KEEP.append(cb)
        old['p'] = user32.SetWindowLongPtrW(hwnd, -4, ctypes.cast(cb, ctypes.c_void_p))
        shell32.DragAcceptFiles(hwnd, True)
        try:                                       # 관리자 권한 실행 시에도 드롭 허용
            for m in (0x233, 0x49, 0x4A):
                user32.ChangeWindowMessageFilterEx(hwnd, m, 1, None)
        except Exception:
            pass
        return True
    except Exception:
        return False


def run_gui():
    import tkinter as tk
    import webbrowser
    from tkinter import ttk, messagebox, filedialog

    root = tk.Tk()
    root.title('Cofoty5 Renamer')
    root.geometry('360x640')

    items = []
    themed = []       # (위젯, {옵션: 테마키})
    btns = []
    all_mode = [False]      # '모두 선택' 켜짐 여부 (목록 줄은 선택 표시 없음)

    def reg(w, **opts):
        themed.append((w, opts))
        w.config(**{k: T[v] for k, v in opts.items()})
        return w

    # ---------- 버튼 ----------
    def style_btn(b):
        on = b._on or b._role == 'pri'
        if on:
            bg, fg, bd, hv = T['accent'], '#ffffff', T['accent'], T['accent2']
        elif b._role == 'warn':
            bg, fg, bd, hv = '#9aa0aa', '#111111', '#6e747e', '#8a909b'
        elif b._role == 'acc':
            bg, fg, bd, hv = T['hover'], T['text'], T['accent'], T['panel2']
        else:
            bg, fg, bd, hv = T['panel2'], T['text'], T['line'], T['hover']
        b._bg, b._hv = bg, hv
        b.config(bg=bg, fg=fg, activebackground=hv, activeforeground=fg, highlightbackground=bd)

    def mk(parent, text, cmd, role='sec'):
        b = tk.Button(parent, text=text, command=cmd, relief='flat', bd=0, font=FB if role == 'pri' else F,
                      padx=1, pady=0, cursor='hand2', highlightthickness=1)
        b._role, b._on = role, False
        style_btn(b)
        b.bind('<Enter>', lambda e: b.config(bg=b._hv))
        b.bind('<Leave>', lambda e: b.config(bg=b._bg))
        btns.append(b)
        return b

    def row_of(parent, specs, ipady=0):
        f = reg(tk.Frame(parent), bg='bg')
        f.pack(fill='x', pady=0)
        for c in range(len(specs)):
            f.columnconfigure(c, weight=1, uniform='b')
        out = []
        for c, (text, cmd, role) in enumerate(specs):
            b = mk(f, text, cmd, role)
            b.grid(row=0, column=c, sticky='ew', padx=1, ipady=ipady)
            out.append(b)
        return out

    def sep(parent, pad=3):
        reg(tk.Frame(parent, height=1), bg='line').pack(fill='x', pady=pad)

    def to_int(s, default=None):
        try:
            return int(str(s).strip())
        except ValueError:
            return default

    # ---------- 입력 대화상자 ----------
    def ask(title, fields):
        win = tk.Toplevel(root)
        win.title(title)
        win.configure(bg=T['bg'])
        win.transient(root)
        win.resizable(False, False)
        vars_ = []
        for r, (label, default, options) in enumerate(fields):
            tk.Label(win, text=label, bg=T['bg'], fg=T['muted'], font=F).grid(row=r, column=0, padx=(12, 6), pady=4, sticky='e')
            v = tk.StringVar(value=default)
            if options:
                w = ttk.Combobox(win, textvariable=v, values=options, state='readonly', width=16, font=F)
            else:
                w = tk.Entry(win, textvariable=v, width=22, font=F, relief='flat', bg=T['panel'], fg=T['text'],
                             insertbackground=T['text'], highlightthickness=1, highlightbackground=T['line'],
                             highlightcolor=T['accent'])
            w.grid(row=r, column=1, padx=(0, 12), pady=4, ipady=2)
            if r == 0:
                w.focus_set()
            vars_.append(v)
        result = {}

        def ok(_e=None):
            result['v'] = [v.get() for v in vars_]
            win.destroy()

        bf = tk.Frame(win, bg=T['bg'])
        bf.grid(row=len(fields), column=0, columnspan=2, pady=(4, 10))
        mk(bf, '확인', ok, 'pri').pack(side='left', padx=4, ipadx=10)
        mk(bf, '취소', win.destroy, 'sec').pack(side='left', padx=4, ipadx=10)
        win.bind('<Return>', ok)
        win.bind('<Escape>', lambda e: win.destroy())
        win.update_idletasks()
        x = root.winfo_rootx() + (root.winfo_width() - win.winfo_width()) // 2
        y = root.winfo_rooty() + (root.winfo_height() - win.winfo_height()) // 3
        win.geometry('+%d+%d' % (max(x, 0), max(y, 0)))
        win.grab_set()
        root.wait_window(win)
        return result.get('v')

    # ---------- 레이아웃: 왼쪽 버튼 열 + 오른쪽 목록 ----------
    reg(root, bg='bg')
    statusbar = reg(tk.Frame(root), bg='bg')
    statusbar.pack(side='bottom', fill='x', padx=6, pady=(0, 3))
    status = tk.StringVar(value='파일을 끌어다 놓으세요.')
    reg(tk.Label(statusbar, textvariable=status, font=F, anchor='w'), bg='bg', fg='muted').pack(side='left')

    side = reg(tk.Frame(root), bg='bg')
    side.pack(side='left', fill='y', padx=(6, 3), pady=6)
    card = reg(tk.Frame(root, highlightthickness=1), bg='list_bg', highlightbackground='line')
    card.pack(side='left', fill='both', expand=True, padx=(3, 6), pady=6)

    st = ttk.Style()
    st.theme_use('clam')
    tree = ttk.Treeview(card, columns=('old', 'new'), show='headings', selectmode='extended')
    tree.heading('old', text='Old Name', anchor='w')
    tree.heading('new', text='New Name', anchor='w')
    tree.column('old', width=120)
    tree.column('new', width=120)
    sb = ttk.Scrollbar(card, orient='vertical', command=tree.yview)
    tree.pack(side='left', fill='both', expand=True)
    sb_shown = [False]

    def sb_set(lo, hi):                          # 스크롤이 필요 없으면 숨김
        sb.set(lo, hi)
        draw_later()
        need = not (float(lo) <= 0.0 and float(hi) >= 1.0)
        if need and not sb_shown[0]:
            sb.pack(side='right', fill='y', before=tree)
            sb_shown[0] = True
        elif not need and sb_shown[0]:
            sb.pack_forget()
            sb_shown[0] = False
    tree.configure(yscrollcommand=sb_set)

    # ---- 열 구분 세로선 + 연한 가로선 (Treeview 위에 1px 프레임을 얹어 그림) ----
    vline = tk.Frame(tree)
    hlines = []
    grid_job = [None]

    def draw_grid():
        grid_job[0] = None
        try:
            vline.config(bg=T['line'])
            vline.place(x=int(tree.column('old', 'width')), y=0, width=1, relheight=1)
            kids = tree.get_children()
            n = len(kids)
            lo, _hi = tree.yview()
            i0 = int(round(lo * n)) if n else 0
            rowh = base = None
            for j in range(i0, min(n, i0 + 3)):
                bb = tree.bbox(kids[j])
                if bb:
                    rowh = bb[3]
                    base = bb[1] + rowh - (j - i0) * rowh      # i0번째 줄의 아래 y
                    break
            ys = []
            if rowh:
                th = tree.winfo_height()
                m, y = i0, base
                while m < n and y <= th:
                    ys.append(y - 1)
                    m += 1
                    y += rowh
            while len(hlines) < len(ys):
                hlines.append(tk.Frame(tree))
            for k, fr in enumerate(hlines):
                if k < len(ys):
                    fr.config(bg=T['grid'])
                    fr.place(x=0, y=ys[k], relwidth=1, height=1)
                else:
                    fr.place_forget()
        except Exception:
            pass

    def draw_later(_e=None):
        if grid_job[0] is None:
            grid_job[0] = root.after_idle(draw_grid)
    empty = reg(tk.Label(card, text='파일을 끌어다 놓으세요', font=F), bg='list_bg', fg='muted')

    def style_tree():                            # 리스트 색도 테마를 따름
        st.configure('Treeview', background=T['list_bg'], fieldbackground=T['list_bg'], foreground=T['text'],
                     rowheight=20, borderwidth=0, font=F)
        st.configure('Treeview.Heading', background=T['head_bg'], foreground=T['muted'], relief='flat',
                     font=FB, padding=3)
        st.map('Treeview', background=[('selected', T['sel'])], foreground=[('selected', T['text'])])
        st.map('Treeview.Heading', background=[('active', T['head_bg'])])
        st.configure('Vertical.TScrollbar', background=T['panel2'], troughcolor=T['list_bg'],
                     bordercolor=T['list_bg'], arrowcolor=T['muted'])

    def apply_theme(name):
        T.update(THEMES[name])
        for w, opts in themed:
            w.config(**{k: T[v] for k, v in opts.items()})
        for b in btns:
            style_btn(b)
        style_tree()
        draw_later()

    # ---------- 목록 갱신 ----------
    def refresh(keep=None):
        sel = keep if keep is not None else [int(i) for i in tree.selection()]
        tree.delete(*tree.get_children())
        for i, it in enumerate(items):
            tree.insert('', 'end', iid=str(i), values=(it.name, it.new_name))
        valid = [str(i) for i in sel if 0 <= i < len(items)]
        if valid:
            tree.selection_set(valid)
        draw_later()
        if items:
            empty.place_forget()
        else:
            empty.place(relx=0.5, rely=0.5, anchor='center')
            if all_mode[0]:
                set_all(False)

    # ---------- 되돌리기 / 다시 실행 기록 ----------
    undo_stack, redo_stack = [], []

    def snap():
        return [(it, it.new_name, it.new_dir) for it in items]

    def record(before):
        if before != snap():
            undo_stack.append(before)
            del undo_stack[:-100]
            redo_stack.clear()

    def restore(state):
        items[:] = [x[0] for x in state]
        for it, n, d in state:
            it.new_name, it.new_dir = n, d

    def undo(_e=None):
        if not undo_stack:
            status.set('더 이상 되돌릴 작업이 없습니다.')
            return 'break'
        redo_stack.append(snap())
        restore(undo_stack.pop())
        refresh([])
        status.set('되돌렸습니다. (Ctrl+Z)')
        return 'break'

    def redo(_e=None):
        if not redo_stack:
            status.set('다시 실행할 작업이 없습니다.')
            return 'break'
        undo_stack.append(snap())
        restore(redo_stack.pop())
        refresh([])
        status.set('다시 실행했습니다. (Ctrl+Y)')
        return 'break'

    def targets():
        sel = sorted(int(i) for i in tree.selection())
        return sel if sel else list(range(len(items)))

    def run_op(fn, label):
        if not items:
            status.set('목록이 비어 있습니다.')
            return
        before = snap()
        ok = skip = 0
        for k, idx in enumerate(targets()):
            it = items[idx]
            r = fn(it.new_name, k)
            if r is None:
                skip += 1
            else:
                it.new_name = r
                ok += 1
        record(before)
        refresh()
        status.set('%s: %d개 적용, %d개 건너뜀' % (label, ok, skip))

    # ---------- 파일 추가 ----------
    def add_paths(paths):
        before = snap()
        existing = {os.path.normcase(it.src) for it in items}
        new = []
        for p in paths:
            if os.path.isdir(p):
                new.extend(os.path.join(p, f) for f in os.listdir(p) if os.path.isfile(os.path.join(p, f)))
            elif os.path.isfile(p):
                new.append(p)
        new = sorted(set(new), key=lambda p: natural_key(os.path.basename(p)))
        for p in new:
            if os.path.normcase(os.path.abspath(p)) not in existing:
                items.append(Item(p))
        record(before)
        refresh()
        status.set('%d개 파일' % len(items))

    def add_dialog():
        ps = filedialog.askopenfilenames(title='파일 추가')
        if ps:
            add_paths(ps)

    def on_files(paths):
        add_paths(paths)

    drop_ok = hook_drop(root, on_files)
    hook_drop(root, on_files, parent=True)
    for w in (side, card, tree, empty, statusbar):
        hook_drop(w, on_files)
    if not drop_ok:
        status.set("드래그 드롭은 Windows에서만 지원됩니다. '파일 추가'를 사용하세요.")

    # ---------- 동작 ----------
    def do_real_rename():
        if not items:
            return
        problems = check_plan(items)
        if problems:
            messagebox.showerror('실제 파일 변경', '변경할 수 없습니다.\n\n' + '\n'.join(problems[:12])
                                 + ('\n...' if len(problems) > 12 else ''))
            return
        cnt = sum(1 for it in items if it.changed)
        if cnt == 0:
            status.set('바뀐 이름이 없습니다.')
            return
        if not messagebox.askyesno('실제 파일 변경', '%d개 파일의 이름을 실제로 변경합니다.\n계속할까요?' % cnt):
            return
        n, err = apply_rename(items)
        if err:
            refresh()
            messagebox.showerror('실제 파일 변경', '오류로 중단하고 되돌렸습니다.\n\n' + err)
        else:
            undo_stack.clear()                  # 실제 파일이 바뀌었으므로 기록 초기화
            redo_stack.clear()
            if clear_var.get():                 # 옵션: 작업 후 목록 비우기
                items.clear()
            refresh()
            status.set('%d개 파일 이름을 변경했습니다.' % n)

    def revert_all():
        if not items:
            return
        if not any(it.changed for it in items):
            status.set('되돌릴 변경이 없습니다.')
            return
        if not messagebox.askyesno('모두 되돌리기', '목록의 모든 파일을 원래 이름으로 되돌립니다.\n계속할까요?',
                                   icon='warning'):
            return
        before = snap()
        for it in items:
            it.new_name, it.new_dir = it.name, it.dir
        record(before)
        refresh()
        status.set('모두 원래 이름으로 되돌렸습니다.')

    def set_all(on):
        all_mode[0] = on
        selall_btn._on = on
        style_btn(selall_btn)

    def sync_sel(_e=None):                      # 줄을 직접 고르면 '모두 선택'은 꺼짐
        if all_mode[0] and tree.selection():
            set_all(False)

    def select_all(_e=None):                    # 버튼만 켜지고 목록에는 색 표시 없음
        if all_mode[0]:
            set_all(False)
        else:
            tree.selection_set([])
            set_all(True)
            status.set('모두 선택: 전체 파일이 대상입니다.')
        return 'break'

    def ctrl_a(_e=None):
        tree.selection_set([])
        set_all(True)
        return 'break'

    def add_folder():
        d = filedialog.askdirectory(title='폴더 추가')
        if d:
            add_paths([d])

    def do_clear_list():
        before = snap()
        items.clear()
        record(before)
        refresh()
        status.set('목록을 비웠습니다.')

    def move_sel(delta):
        sel = sorted(int(i) for i in tree.selection())
        if not sel:
            return
        before = snap()
        moved = []
        for i in (sel if delta < 0 else sel[::-1]):
            j = i + delta
            if 0 <= j < len(items) and j not in sel:
                items[i], items[j] = items[j], items[i]
                moved.append(j)
            else:
                moved.append(i)
        record(before)
        refresh(moved)
        tree.focus_set()

    def edit_selected(_e=None):
        if reorder_btn._on:
            return
        sel = tree.selection()
        if len(sel) != 1:
            return
        it = items[int(sel[0])]
        r = ask('직접 바꾸기', [('새 이름', it.new_name, None)])
        if r and r[0].strip():
            before = snap()
            it.new_name = r[0].strip()
            record(before)
            refresh()

    def delete_selected(_e=None):
        before = snap()
        for i in sorted((int(s) for s in tree.selection()), reverse=True):
            items.pop(i)
        record(before)
        refresh([])

    # ---------- 드래그로 순서 변경 ----------
    drag = {'ids': None, 'before': None}

    def toggle_reorder():
        reorder_btn._on = not reorder_btn._on
        on = reorder_btn._on
        style_btn(reorder_btn)
        reorder_btn.config(text='직접순서 ON' if on else '직접순서변경')
        tree.config(cursor='fleur' if on else '')
        tree.focus_set()
        status.set('목록의 파일을 끌어서 순서를 바꾸세요.' if on else '직접순서변경 해제')

    def on_press(e):
        if not reorder_btn._on:
            return None
        row = tree.identify_row(e.y)
        if not row:
            drag['ids'] = None
            return 'break'
        if row not in tree.selection():
            tree.selection_set(row)
        drag['ids'] = list(tree.selection())
        drag['before'] = snap()
        return 'break'

    def on_motion(e):
        if not reorder_btn._on or not drag['ids']:
            return None
        t = tree.identify_row(e.y)
        if not t or t in drag['ids']:
            return 'break'
        ids = sorted(int(i) for i in drag['ids'])
        ti = int(t)
        target_item = items[ti]
        moving = [items[i] for i in ids]
        rest = [it for i, it in enumerate(items) if i not in ids]
        tpos = rest.index(target_item)
        pos = tpos if ti < ids[0] else tpos + 1
        rest[pos:pos] = moving
        items[:] = rest
        new_ids = list(range(pos, pos + len(moving)))
        drag['ids'] = [str(i) for i in new_ids]
        refresh(new_ids)
        return 'break'

    def on_release(e):
        if reorder_btn._on:
            if drag['before'] is not None:
                record(drag['before'])
                drag['before'] = None
            drag['ids'] = None
            return 'break'
        return None

    tree.bind('<ButtonPress-1>', on_press)
    tree.bind('<B1-Motion>', on_motion)
    tree.bind('<ButtonRelease-1>', on_release)
    tree.bind('<Double-1>', edit_selected)
    tree.bind('<Configure>', draw_later, add='+')
    tree.bind('<ButtonRelease-1>', draw_later, add='+')

    # ---------- 기능 ----------
    def f_replace():
        r = ask('문자열 바꾸기', [('찾을 문자열', '', None), ('바꿀 문자열', '', None)])
        if r:
            run_op(lambda n, k: replace_text(n, r[0], r[1]), '문자열 바꾸기')

    def f_prefix():
        r = ask('앞이름 붙이기', [('붙일 문자열', '', None)])
        if r:
            run_op(lambda n, k: add_prefix(n, r[0]), '앞이름 붙이기')

    def f_suffix():
        r = ask('뒷이름 붙이기', [('붙일 문자열', '', None)])
        if r:
            run_op(lambda n, k: add_suffix(n, r[0]), '뒷이름 붙이기')

    def f_pad():
        r = ask('자리수 맞추기', [('자리수', '3', None)])
        w = to_int(r[0]) if r else None
        if w and w > 0:
            run_op(lambda n, k: pad_digits(n, w), '자리수 맞추기')

    def f_number():
        r = ask('번호 붙이기', [('시작 번호', '1', None), ('자리수', '3', None), ('위치', '앞', ['앞', '뒤'])])
        if r:
            start, width = to_int(r[0], 1), to_int(r[1], 1)
            run_op(lambda n, k: add_number(n, start + k, width, r[2] == '앞'), '번호 붙이기')

    def f_add_ext():
        r = ask('확장자 추가', [('확장자', '', None)])
        if r:
            run_op(lambda n, k: add_ext(n, r[0].strip()), '확장자 추가')

    def f_change_ext():
        r = ask('확장자 변경', [('새 확장자', '', None)])
        if r and r[0].strip():
            run_op(lambda n, k: change_ext(n, r[0].strip()), '확장자 변경')

    last_count = ['5']

    def ask_count(title):
        r = ask(title, [('지울 글자 수', last_count[0], None)])
        if not r:
            return None
        n = to_int(r[0])
        if n is None or n <= 0:
            status.set('1 이상의 숫자를 입력하세요.')
            return None
        last_count[0] = str(n)
        return n

    def f_strip_front():
        n = ask_count('앞부터 지우기')
        if n:
            run_op(lambda nm, k: strip_front(nm, n), '앞 %d글자 삭제' % n)

    def f_strip_back():
        n = ask_count('뒤부터 지우기')
        if n:
            run_op(lambda nm, k: strip_back(nm, n), '뒤 %d글자 삭제' % n)

    # ---------- 왼쪽 버튼 열 (한 줄에 하나, 최소 폭) ----------
    def one(parent, text, cmd, role='sec', ipady=0):
        return row_of(parent, [(text, cmd, role)], ipady)[0]

    clear_var = tk.BooleanVar(value=True)
    bot = reg(tk.Frame(side), bg='bg')          # 하단 고정 영역을 먼저 배치(창이 낮아도 안 잘림)
    bot.pack(side='bottom', fill='x')

    # 파일/추가 | 폴더/추가 : 좌우 폭을 반반 (높이는 두 줄 글자 높이)
    sq = reg(tk.Frame(side), bg='bg')
    sq.pack(fill='x')
    for c, (t, cmd) in enumerate([('파일\n추가', add_dialog), ('폴더\n추가', add_folder)]):
        sq.columnconfigure(c, weight=1, uniform='q')
        mk(sq, t, cmd, 'sec').grid(row=0, column=c, sticky='nsew', padx=1)

    sep(side)
    one(side, '모두 되돌리기', revert_all, 'warn', ipady=5)        # 높이 1.5배
    row_of(side, [('↺ 취소', undo, 'sec'), ('↻ 재실행', redo, 'sec')])
    sep(side, pad=10)                           # 위험 버튼 구역과 간격을 넓게
    # ---- 접을 수 있는 4개 묶음 (머리 버튼 옆의 작은 +/- 버튼으로 접기) ----
    groups = []

    def group(head, members):
        frame = reg(tk.Frame(side), bg='bg')
        frame.pack(fill='x')
        hr = reg(tk.Frame(frame), bg='bg')
        hr.pack(fill='x')
        hr.columnconfigure(0, weight=1)
        hb = mk(hr, head[0], head[1], 'sec')
        hb.config(padx=11)                       # 왼쪽 접기 버튼 자리만큼 양옆 여백 → 글자는 중앙 유지
        hb.grid(row=0, column=0, sticky='nsew', padx=1)
        fb = mk(hr, '-', None, 'sec')
        fb.config(padx=0, font=FB)
        fb.place(in_=hr, x=2, y=1, width=10, relheight=1, height=-2)   # 머리 버튼 왼쪽 끝에 얹음
        body = reg(tk.Frame(frame), bg='bg')
        body.pack(fill='x')
        for t, c in members:
            one(body, t, c)
        g = dict(body=body, fb=fb, manual=False, auto=False, sav=0)
        fb.config(command=lambda: toggle_group(g))
        groups.append(g)

    def apply_groups():
        for g in groups:
            col = g['manual'] or g['auto']
            if col and g['body'].winfo_manager():
                g['body'].pack_forget()
            elif not col and not g['body'].winfo_manager():
                g['body'].pack(fill='x')
            g['fb'].config(text='+' if col else '-')

    dims = {'all': 0}

    def relayout(_e=None):
        """창 높이가 모자라면 아래 묶음부터 자동으로 접고, 넉넉해지면 다시 펼친다 (직접 접은 것은 유지)."""
        if not dims['all']:
            return
        h = root.winfo_height()
        if h < 50:
            return
        need = dims['all'] - sum(g['sav'] for g in groups if g['manual'])
        for g in groups:
            g['auto'] = False
        for g in reversed(groups):
            if need <= h:
                break
            if not g['manual']:
                g['auto'] = True
                need -= g['sav']
        apply_groups()

    def toggle_group(g):
        if g['auto'] and not g['manual']:
            status.set('창 높이를 늘리면 펼쳐집니다.')
            return
        g['manual'] = not g['manual']
        relayout()

    group(('문자열 바꾸기', f_replace), [('앞부터 지우기', f_strip_front), ('뒤부터 지우기', f_strip_back)])
    sep(side)
    group(('앞이름 붙이기', f_prefix), [('뒷이름 붙이기', f_suffix)])
    sep(side)
    group(('이름 지우기', lambda: run_op(lambda n, k: clear_name(n), '이름 지우기')),
          [('숫자만 남기기', lambda: run_op(lambda n, k: digits_only(n), '숫자만 남기기')),
           ('자리수 맞추기', f_pad), ('번호 붙이기', f_number)])
    sep(side)
    group(('확장자 변경', f_change_ext),
          [('확장자 삭제', lambda: run_op(lambda n, k: delete_ext(n), '확장자 삭제')),
           ('확장자 추가', f_add_ext)])
    sep(side)
    selall_btn = one(side, '모두 선택', select_all, 'sec', ipady=9)      # 세로 높이 2배
    reorder_btn = one(side, '직접순서변경', toggle_reorder, 'acc')
    row_of(side, [('↑ 위', lambda: move_sel(-1), 'sec'), ('아래 ↓', lambda: move_sel(1), 'sec')])

    # ---- 하단: 실행 / 옵션 / 목록비우기 / 테마 ----
    sep(bot)
    one(bot, '실제 파일 변경', do_real_rename, 'pri', ipady=9)      # 높이 2배
    reg(tk.Checkbutton(bot, text='자동목록비우기', variable=clear_var, font=F, anchor='w', bd=0,
                       highlightthickness=0, cursor='hand2'),
        bg='bg', fg='text', activebackground='bg', activeforeground='text', selectcolor='panel'
        ).pack(fill='x')
    one(bot, '목록비우기', do_clear_list)
    th = reg(tk.Frame(bot), bg='bg')
    th.pack(fill='x', pady=(3, 0))
    for c, (txt, name) in enumerate([('☀', 'light'), ('◐', 'mid'), ('☾', 'dark')]):
        th.columnconfigure(c, weight=1, uniform='t')
        b = mk(th, txt, lambda n=name: apply_theme(n), 'sec')
        b.grid(row=0, column=c, sticky='ew', padx=1)
    lk = reg(tk.Label(bot, text='완성형5번유형 ↗', font=('Malgun Gothic', 7, 'underline'), cursor='hand2'),
             bg='bg', fg='muted')
    lk.pack(anchor='w', pady=(3, 0))
    lk.bind('<Button-1>', lambda e: webbrowser.open(LINK))

    root.bind('<Control-s>', lambda e: do_real_rename())
    tree.bind('<Control-a>', ctrl_a)
    tree.bind('<<TreeviewSelect>>', sync_sel)
    root.bind('<Control-l>', lambda e: do_clear_list())
    root.bind('<Control-z>', undo)
    root.bind('<Control-y>', redo)
    root.bind('<Control-Z>', redo)
    for key, d in (('Up', -1), ('Left', -1), ('Down', 1), ('Right', 1)):
        tree.bind('<%s>' % key, lambda e, d=d: (move_sel(d), 'break')[1])
    tree.bind('<less>', lambda e: move_sel(-1))
    tree.bind('<greater>', lambda e: move_sel(1))
    tree.bind('<comma>', lambda e: move_sel(-1))
    tree.bind('<period>', lambda e: move_sel(1))
    tree.bind('<Delete>', delete_selected)

    style_tree()
    refresh()
    tree.focus_set()

    # 높이 측정: 모두 펼친 높이 / 묶음별 접을 때 줄어드는 높이 → 최소 높이 = 모두 접은 높이
    root.update_idletasks()
    for g in groups:
        g['sav'] = g['body'].winfo_reqheight()
    dims['all'] = root.winfo_reqheight()
    root.minsize(320, dims['all'] - sum(g['sav'] for g in groups))
    root.geometry('360x%d' % dims['all'])
    root.bind('<Configure>', lambda e: relayout() if e.widget is root else None)
    root.mainloop()


if __name__ == '__main__':
    run_gui()
