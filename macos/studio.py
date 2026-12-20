"""Knob Studio for macOS. Hardware assignments only."""
import sys
import threading
from queue import SimpleQueue
import updates
from pathlib import Path
from PySide6.QtCore import QSettings, QThread, Signal, Qt, QTimer
from PySide6.QtWidgets import (QApplication, QButtonGroup, QComboBox, QFileDialog,
    QFrame, QGridLayout, QHBoxLayout, QLabel, QMainWindow, QMenu, QMessageBox,
    QPushButton, QSpinBox, QTabWidget, QVBoxLayout, QWidget)
from device import Action, DeviceError, Layout, MEDIA, MOUSE, communicate, load_profile, dump_profile

KEYS = {i + 4: chr(65+i) for i in range(26)}
KEYS.update(enumerate('1234567890', 30))
KEYS.update(enumerate(['Return','Esc','Backspace','Tab','Space','-','=','[',']','\\','#',';',"'",
                      chr(96),',','.','/','Caps Lock'], 40))
KEYS.update(enumerate(['Print','Scroll Lock','Pause','Insert','Home','PgUp','Delete','End',
                      'PgDn','→','←','↓','↑','Num Lock','Num /','Num *','Num −','Num +',
                      'Num Enter'] + ['Num '+c for c in '1234567890.'], 70))
for n in range(12):
    KEYS[n+58], KEYS[n+104] = 'F'+str(n+1), 'F'+str(n+13)
MODS = ['Ctrl', 'Shift', '⌥', '⌘', 'R Ctrl', 'R Shift', 'R ⌥', 'R ⌘']
CTRL, SHIFT, GUI = 0x100, 0x200, 0x800
KEY_CODES = {name: code for code, name in KEYS.items()}

STYLE = """
QWidget {background:#12151b;color:#eff4fa;font:14px 'Helvetica Neue'}
QFrame#card, QFrame#card QLabel, QTabWidget::pane {background:#1b1f27;border-radius:15px}
QLabel#logo {font-size:24px;font-weight:bold}
QLabel#value {font-size:18px;color:#76e6c1;font-weight:bold}
QLabel#hint {color:#b4bfce}
QPushButton, QComboBox, QSpinBox, QTabBar::tab {
 background:#2b303b;border:1px solid #353d49;padding:9px 10px;border-radius:7px}
QTabBar::tab {padding:8px 7px;margin:2px}
QPushButton:hover {background:#3a424e}
QPushButton:checked, QPushButton#primary, QTabBar::tab:selected {
 background:#78e6c2;color:#0f3027;font-weight:bold}
QPushButton:disabled {background:#242932;color:#717d8c}
QPushButton#cap {font-size:16px;font-weight:bold;border-bottom:4px solid #111419}
QPushButton[dirty="true"] {border:1px solid #fac873}
QPushButton::menu-indicator {subcontrol-position:right center;right:5px}
QPushButton#menu {padding-right:23px}
QMenu {background:#20252e;border:1px solid #414a59;padding:5px}
QMenu::item {padding:8px 26px 8px 12px;border-radius:5px}
QMenu::item:selected {background:#315247;color:#a6f5dc}
QMenu::item:disabled {color:#788497}
QComboBox QAbstractItemView {background:#262a34;selection-background-color:#376758}
"""


def chord(value):
    parts = [name for i, name in enumerate(MODS) if value & (256 << i)]
    if value & 255:
        parts.append(KEYS.get(value & 255, str(value & 255)))
    return '+'.join(parts) or '—'


def button(text, fn):
    b = QPushButton(text)
    b.clicked.connect(lambda checked=False: fn())
    return b


def menu_button(text):
    b = QPushButton(text)
    b.setObjectName('menu')
    b.setMenu(QMenu(b))
    return b


def stack(layout, *items):
    for w in items:
        if isinstance(w, (QHBoxLayout, QVBoxLayout, QGridLayout)):
            layout.addLayout(w)
        else:
            layout.addWidget(w)
    return layout


def row(*items):
    return stack(QHBoxLayout(), *items)


class Worker(QThread):
    result = Signal(object, str)

    def __init__(self, base, plan):
        super().__init__()
        self.base, self.plan = base, plan

    def run(self):
        try:
            self.result.emit(communicate(self.base, self.plan), '')
        except DeviceError as exc:
            self.result.emit(None, str(exc))
        except Exception:
            self.result.emit(None, 'usb')


class Studio(QMainWindow):
    def __init__(self, demo=False):
        super().__init__()
        self.setWindowTitle("Knob Studio")
        self.resize(1140, 715)
        self.settings = QSettings("KnobStudio", "MiniKeyboard")
        self.en = self.settings.value('language', 'ru') == 'en'
        self.base, self.plan, self.layer, self.key = Layout(), Layout(), 1, 1
        self.job = None
        self.update_package = None
        self.installing = False
        self.status = ''
        self.make_ui()
        if not demo:
            QTimer.singleShot(0, self.read_device)
            self.results = SimpleQueue()
            self.timer = QTimer(self)
            self.timer.timeout.connect(self.check_download)
            self.timer.start(1000)
            threading.Thread(target=self.download_update, args=(self.results,), daemon=True).start()

    @staticmethod
    def download_update(results):
        try:
            results.put(updates.check())
        except Exception:
            results.put(None)

    def check_download(self):
        if self.results.empty() or self.job or QApplication.activeModalWidget():
            return
        self.timer.stop()
        result = self.results.get()
        if self.installing:
            self.installing = False
            if result is True:
                self.close()
                return
            self.centralWidget().setEnabled(True)
            QMessageBox.warning(self, "Knob Studio", self.t(
                "Установка не удалась. Проверьте доступ к папке приложения и архив в Загрузках.",
                "Could not install. Check the app folder permissions and the archive in Downloads."))
        else:
            self.update_package = result
        self.refresh_update_button()

    def refresh_update_button(self):
        if not self.update_package:
            self.update_button.hide()
            return
        text = self.t("Обновить до ", "Update to ") + self.update_package.tag[1:]
        self.update_button.setText(self.t("Установка…", "Installing…") if self.installing else text)
        self.update_button.show()

    def install_update(self):
        if self.installing or self.job or not self.update_package:
            return
        if self.changes():
            QMessageBox.information(self, "Knob Studio", self.t(
                "Сначала запишите изменения или отмените правки, затем нажмите «Обновить».",
                "Apply or discard your pending changes before updating."))
            return
        self.installing = True
        self.refresh_update_button()
        self.centralWidget().setEnabled(False)
        self.timer.start(250)
        threading.Thread(target=self.replace_app, args=(self.results, self.update_package), daemon=True).start()

    @staticmethod
    def replace_app(results, package):
        try:
            updates.install(package)
        except Exception:
            results.put(False)
        else:
            results.put(True)

    def t(self, ru, en):
        return en if self.en else ru

    def label(self, text, style='hint'):
        widget = QLabel(text)
        widget.setObjectName(style)
        widget.setWordWrap(True)
        return widget

    @property
    def slot(self):
        return self.layer, self.key

    def change_model(self, index):
        model = self.models.itemData(index)
        if self.base or self.changes() or self.job or model == self.plan.model:
            return
        self.base, self.plan = Layout(model), Layout(model)
        self.layer, self.key = 1, 1
        self.make_ui()

    def make_ui(self):
        t = self.t
        self.media = dict(zip(MEDIA, t(
            "Громче|Тише|Без звука|Пуск / пауза|Пред. трек|След. трек|Стоп|Яркость +|Яркость −|Калькулятор|Компьютер|Почта|Домой|Назад|Вперёд|Обновить|Бас +|Бас −|Высокие +|Высокие −",
            "Volume up|Volume down|Mute|Play / pause|Previous|Next|Stop|Brighter|Dimmer|Calculator|Computer|Email|Home|Back|Forward|Refresh|Bass +|Bass −|Treble +|Treble −").split('|')))
        self.mouse = dict(zip(MOUSE, t(
            "Левая кнопка|Правая кнопка|Средняя кнопка|Вверх|Вниз|Ctrl + вверх|Ctrl + вниз|Shift + вверх|Shift + вниз|Alt + вверх|Alt + вниз",
            "Left click|Right click|Middle click|Scroll up|Scroll down|Ctrl + up|Ctrl + down|Shift + up|Shift + down|Alt + up|Alt + down").split('|')))
        self.modes = t("Выключить|Постоянный свет|Волна|Двойная волна|При нажатии|Белый свет",
                       "Off|Steady|Ripple|Double ripple|On press|White light").split('|')
        root = QWidget()
        self.setCentralWidget(root)
        main = QVBoxLayout(root)
        main.setContentsMargins(24,22,24,22)
        main.setSpacing(18)
        header = row(self.label("Knob Studio", "logo"))
        header.addStretch()
        self.update_button = button("", self.install_update)
        self.update_button.setObjectName('primary')
        header.addWidget(self.update_button)
        self.refresh_update_button()
        stack(header, button(t("Открыть профиль","Open profile"),self.open_file),
              button(t("Сохранить в файл","Save profile"),self.save_file),
              button("RU" if self.en else "EN", self.language))
        main.addLayout(header)
        content = QHBoxLayout()
        main.addLayout(content, 1)
        left, right = QFrame(), QFrame()
        for panel in [left,right]:
            panel.setObjectName("card")
        content.addWidget(left, 6)
        content.addWidget(right, 5)
        l = QVBoxLayout(left)
        l.setContentsMargins(19,22,19,22)
        keys, knobs = self.plan.model
        self.models = QComboBox()
        for n in range(1, 16):
            for d in range(4):
                self.models.addItem(f'{n} + {d}', (n,d))
        self.models.setCurrentIndex((keys-1)*4+knobs)
        self.models.activated.connect(self.change_model)
        self.models.setToolTip(t('Клавиши + ручки','Keys + knobs'))
        top = row(self.label("Mini Keyboard","value"), self.models)
        top.addStretch()
        top.addWidget(QLabel(t("Слой","Layer")))
        self.layers = []
        for n in (1,2,3):
            b = button(str(n),lambda n=n:self.select(n,self.key))
            b.setCheckable(True)
            top.addWidget(b)
            self.layers.append(b)
        l.addLayout(top)
        grid = QGridLayout()
        grid.setSpacing(8)
        l.addLayout(grid, 1)
        self.controls = {}
        cols = keys if keys<=3 else 2 if keys==4 else 3 if keys<=9 else 4 if keys<=12 else 5
        for k in self.plan.ids:
            b = button("",lambda k=k:self.select(self.layer,k))
            self.controls[k] = b
            b.setCheckable(True)
            if k < 16:
                b.setObjectName('cap')
                b.setMinimumSize(86,72)
                grid.addWidget(b,(k-1)//cols,(k-1)%cols)
        for i in range(knobs):
            l.addLayout(row(QLabel('K'+str(i+1)),*[self.controls[j] for j in range(16+3*i,19+3*i)]))
        if knobs:
            l.addWidget(self.label(t("↶ Влево     ● Нажатие     ↷ Вправо","↶ Turn left     ● Press     ↷ Turn right")))
        self.copy_button = menu_button(t('Копировать слой', 'Copy layer'))
        for target in (1, 2, 3):
            item = self.copy_button.menu().addAction(t("На слой ", "To layer ") + str(target))
            item.triggered.connect(lambda checked=False, n=target: self.copy_layer(n))
        l.addLayout(row(self.label(t("После записи сочетания работают без Knob Studio.",
                                     "Once written, shortcuts work without Knob Studio.")),
                        self.copy_button))
        r = QVBoxLayout(right)
        r.setContentsMargins(18,18,18,18)
        self.title = self.label("",'value')
        self.preview = self.label("")
        self.tabs = QTabWidget()
        stack(r,row(self.title,self.preset_button()),self.preview,self.tabs)
        self.make_tabs()
        r.addWidget(button(t("Вернуть назначение","Revert assignment"),self.revert))
        self.footer = self.label('')
        self.apply = button(t("Записать в память","Write to device"),self.write_device)
        self.apply.setObjectName('primary')
        self.undo = button(t("Отменить правки","Discard edits"),self.discard)
        bottom = row(self.footer,button(t("Считать по USB","Read USB"),self.read_device),self.undo,self.apply)
        bottom.setStretch(0,1)
        main.addLayout(bottom)
        self.select(self.layer,self.key)

    def preset_button(self):
        t = self.t
        b = menu_button(t('Готовые сочетания', 'Quick shortcuts'))
        b.setToolTip(t("Для выбранной клавиши или ручки. ⌘ соответствует Win на ПК.",
                       "For the selected key or knob. ⌘ is the Windows key on a PC."))
        mac = b.menu().addMenu("macOS")
        win = b.menu().addMenu("Windows")
        pinned = win.addMenu(t("Приложения на панели задач", "Taskbar apps"))

        def add(menu, name, modifiers, key):
            value = modifiers | KEY_CODES[key]
            label = chord(value) if menu is mac else chord(value).replace('⌘', 'Win')
            item = menu.addAction(name + "\t" + label)
            item.triggered.connect(lambda checked=False: self.assign_preset(value))

        add(mac, 'Spotlight', GUI, 'Space')
        add(mac, t("Снимок области", "Capture selection"), GUI | SHIFT, '4')
        add(mac, t("Снимок экрана", "Capture screen"), GUI | SHIFT, '3')
        add(mac, 'Mission Control', CTRL, '↑')
        add(mac, t("Предыдущий рабочий стол", "Previous desktop"), CTRL, '←')
        add(mac, t("Следующий рабочий стол", "Next desktop"), CTRL, '→')
        add(mac, t("К папке в Finder", "Go to folder in Finder"), GUI | SHIFT, 'G')
        add(win, t("Проводник", "File Explorer"), GUI, 'E')
        add(win, t("Снимок области", "Capture selection"), GUI | SHIFT, 'S')
        add(win, t("Показать рабочий стол", "Show desktop"), GUI, 'D')
        add(win, t("Представление задач", "Task view"), GUI, 'Tab')
        add(win, t("Предыдущий рабочий стол", "Previous desktop"), GUI | CTRL, '←')
        add(win, t("Следующий рабочий стол", "Next desktop"), GUI | CTRL, '→')
        for n, key in enumerate('1234567890', 1):
            add(pinned, t("Приложение ", "App ") + str(n), GUI, key)
        return b

    def assign_preset(self, value):
        self.plan[self.slot] = Action(1, (value,))
        self.select(*self.slot)

    def copy_layer(self, target):
        if self.job or target not in (1, 2, 3) or target == self.layer:
            return
        t = self.t
        edits = {}
        for key in self.plan.ids:
            act = self.plan.get((self.layer, key))
            previous = self.plan.get((target, key))
            if act is None or act == previous:
                continue
            # Keep potential Windows PC action triggers unique on both layers.
            if any(a and a.kind == 1 and any(104 <= (v & 255) <= 115 for v in a.values)
                   for a in (act, previous)):
                continue
            try:
                act.validate((target, key))
            except DeviceError:
                QMessageBox.warning(self, 'Knob Studio', t(
                    "В исходном слое есть неподдерживаемое действие. Копирование отменено.",
                    "The source layer contains an unsupported action. Copy cancelled."))
                return
            edits[target, key] = act
        if not edits:
            QMessageBox.information(self, 'Knob Studio', t(
                "Все выбранные назначения уже совпадают.", "All assigned controls already match."))
            return
        if self.ask(t(
                f"Скопировать назначения со слоя {self.layer} на слой {target}?\n"
                f"Изменится назначений — {len(edits)}. Подсветка и F13–F24 останутся прежними.\n"
                "Для сохранения на контроллере нажмите «Записать в память».",
                f"Copy assignments from layer {self.layer} to layer {target}?\n"
                f"{len(edits)} assignments will change. Lighting and F13–F24 stay as they are.\n"
                "Use Write to device to save your edits on the pad.")):
            self.plan.update(edits)
            self.select(target, self.key)

    def make_tabs(self):
        t = self.t
        def tab(name):
            view = QWidget()
            self.tabs.addTab(view,name)
            return QVBoxLayout(view)
        keyboard = tab(t("Клавиши","Keys"))
        self.key_choice = QComboBox()
        for k,label in KEYS.items():
            self.key_choice.addItem(label,k)
        self.modifiers = []
        for label in MODS[:4]:
            b = QPushButton(label)
            b.setCheckable(True)
            self.modifiers.append(b)
        self.delay = QSpinBox()
        self.delay.setRange(0,6000)
        self.delay.setSuffix(t(' мс',' ms'))
        stack(keyboard,self.key_choice,row(*self.modifiers),
              button(t("Назначить сочетание","Assign shortcut"),self.assign_key),
              self.label(t("Макрос до 18 шагов","Macro up to 18 steps")),
              row(button(t("Добавить шаг","Append step"),self.append_step),
                  button(t("Удалить шаг","Remove last"),self.pop_step)),
              row(QLabel(t("Интервал","Delay")),self.delay),
              button(t("Отключить кнопку","Disable control"),lambda:self.set_action(Action(1,(0,)))))
        self.delay.valueChanged.connect(self.change_delay)
        keyboard.addStretch()
        for kind,name,options in [(2,t("Медиа","Media"),self.media),(3,t("Мышь","Mouse"),self.mouse)]:
            v = tab(name)
            grid = QGridLayout()
            for i,(code,label) in enumerate(options.items()):
                b = button(label,lambda k=kind,x=code:self.set_action(Action(k,(x,))))
                grid.addWidget(b,i//2,i%2)
            v.addLayout(grid)
            v.addStretch()
        lighting = tab(t("Подсветка","Lighting"))
        self.mode,self.color = QComboBox(),QComboBox()
        self.mode.addItems(self.modes)
        self.color.addItems(t("Красный|Оранжевый|Жёлтый|Зелёный|Голубой|Синий|Фиолетовый",
                              "Red|Orange|Yellow|Green|Cyan|Blue|Purple").split('|'))
        stack(lighting,self.label(t("Для всего слоя","Applies to the entire layer")),self.mode,self.color,
              button(t("Назначить слою","Set layer lighting"),self.set_led),
              self.label(t("Устройство не сообщает текущую подсветку. Проверьте её после записи.",
                           "Lighting cannot be read back. Check the effect after writing.")))
        lighting.addStretch()

    def language(self):
        self.en = not self.en
        self.settings.setValue('language','en' if self.en else 'ru')
        self.make_ui()

    def describe(self,a):
        if not a:
            return '—'
        if a.kind == 1:
            return ' → '.join(map(chord,a.values))
        if a.kind == 8:
            return self.modes[a.values[0]&15]
        return {2:self.media,3:self.mouse}.get(a.kind,{}).get(a.values[0],'—' if not a.values[0] else 'HID')

    def select(self,layer,key):
        self.layer,self.key = layer,key
        a = self.plan.get(self.slot)
        self.tabs.setCurrentIndex({2:1,3:2}.get(a.kind if a else 1,0))
        v = a.values[-1] if a and a.kind == 1 else 4
        self.key_choice.setCurrentIndex(max(0,self.key_choice.findData(v&255)))
        for i,b in enumerate(self.modifiers):
            b.setChecked(bool(v & (256 << i)))
        self.delay.blockSignals(True)
        self.delay.setValue(a.delay if a else 0)
        self.delay.blockSignals(False)
        led = self.plan.get((layer,0))
        color = led.values[0] if led else 0
        self.mode.setCurrentIndex(color&15)
        self.color.setCurrentIndex(max(0,(color>>4)-1))
        self.update_ui()

    def changes(self):
        return [s for s,a in self.plan.items() if self.base.get(s) != a]

    def update_ui(self):
        t = self.t
        pending = self.changes()
        self.models.setEnabled(not self.base and not pending)
        self.copy_button.setEnabled(any((self.layer,k) in self.plan for k in self.plan.ids))
        for n,item in enumerate(self.copy_button.menu().actions(),1):
            item.setEnabled(n != self.layer)
        for n,b in enumerate(self.layers,1):
            b.setChecked(n==self.layer)
            b.setText(str(n)+(' •' if any(s[0]==n for s in pending) else ''))
        for k,b in self.controls.items():
            s = self.layer,k
            label = self.describe(self.plan.get(s))
            short = label if len(label)<=9 else label[:8]+'…'
            b.setText((f'{k:02}\n' if k<16 else ('↶ ','● ','↷ ')[(k-16)%3])+short)
            b.setToolTip(label)
            b.setChecked(k==self.key)
            b.setProperty('dirty',s in pending)
            b.style().unpolish(b)
            b.style().polish(b)
        k = self.key
        self.title.setText(t('Клавиша ','Key ')+str(k) if k<16 else
                           'K'+str(1+(k-16)//3)+' · '+t('Влево|Нажатие|Вправо','Left|Press|Right').split('|')[(k-16)%3])
        self.preview.setText(self.describe(self.plan.get(self.slot)))
        self.apply.setEnabled(bool(pending and self.base))
        self.undo.setEnabled(bool(pending))
        self.footer.setText(self.status + (t("  •  Правок ","  •  Edits ")+str(len(pending)) if pending else ''))

    def key_code(self):
        return self.key_choice.currentData() + sum(256<<i for i,b in enumerate(self.modifiers) if b.isChecked())

    def assign_key(self):
        self.set_action(Action(1,(self.key_code(),),self.delay.value()))

    def set_action(self,act):
        self.plan[self.slot] = act
        self.update_ui()

    def change_delay(self,n):
        a = self.plan.get(self.slot)
        if a and a.kind==1:
            self.set_action(Action(1,a.values,n))

    def append_step(self):
        a = self.plan.get(self.slot)
        seq = a.values if a and a.kind==1 and a.values!=(0,) else ()
        if len(seq)<18:
            self.set_action(Action(1,seq+(self.key_code(),),self.delay.value()))

    def pop_step(self):
        a = self.plan.get(self.slot)
        if a and a.kind==1:
            self.set_action(Action(1,a.values[:-1] or (0,),self.delay.value()))

    def set_led(self):
        mode = self.mode.currentIndex()
        value = mode if mode in (0,5) else mode+(1+self.color.currentIndex())*16
        self.plan[self.layer,0] = Action(8,(value,))
        self.update_ui()

    def revert(self):
        if self.slot in self.base:
            self.plan[self.slot] = self.base[self.slot]
        else:
            self.plan.pop(self.slot,None)
        self.select(*self.slot)

    def ask(self,text):
        return QMessageBox.question(self,'Knob Studio',text,QMessageBox.Yes|QMessageBox.No,QMessageBox.No)==QMessageBox.Yes

    def discard(self):
        if self.ask(self.t("Отменить все правки?","Discard all edits?")):
            self.plan = self.base.copy()
            self.select(*self.slot)

    def open_file(self):
        path,_ = QFileDialog.getOpenFileName(self,'Knob Studio','','Knob Studio (*.knob)')
        if not path:
            return
        try:
            if Path(path).stat().st_size>40000:
                raise ValueError()
            imported = load_profile(Path(path).read_text(encoding='utf-8-sig'))
            if self.changes() and not self.ask(self.t("Заменить правки?","Replace edits?")):
                return
            if self.base and self.base.model != imported.model:
                raise DeviceError("model")
            if not self.base:
                self.base = Layout(imported.model)
            self.plan = self.base.copy()
            self.plan.update(imported)
            self.layer, self.key = 1, 1
            self.make_ui()
        except (ValueError,OSError,DeviceError):
            QMessageBox.warning(self,'Knob Studio',self.t('Ошибка профиля','Invalid profile'))

    def save_file(self):
        try:
            data = dump_profile(self.plan)
            path,_ = QFileDialog.getSaveFileName(self,'Knob Studio','Mini Keyboard.knob','Knob Studio (*.knob)')
            if path:
                Path(path).write_text(data,encoding='utf-8')
        except (OSError,DeviceError):
            QMessageBox.warning(self,'Knob Studio',self.t('Не удалось сохранить профиль','Could not save profile'))

    def read_device(self):
        self.start_job(False)

    def write_device(self):
        if self.base and self.ask(self.t('Записать правки в контроллер?','Write edits to the pad?')):
            self.start_job(True)

    def start_job(self,writing):
        if self.job:
            return
        self.writing = writing
        self.pending = {s:self.plan[s] for s in self.changes()}
        self.status = self.t('Обмен по USB…','USB in progress…')
        self.update_ui()
        self.centralWidget().setEnabled(False)
        self.job = Worker(self.base.copy(),self.plan.copy() if writing else None)
        self.job.result.connect(self.finish)
        self.job.start()

    def finish(self,layout,error):
        self.job.wait()
        self.job.deleteLater()
        self.job = None
        self.centralWidget().setEnabled(True)
        t = self.t
        if error:
            self.status = {'missing':t("Подключите Mini Keyboard и нажмите «Считать по USB»","Connect the pad and click Read USB"),
                'multiple':t('Оставьте один контроллер','Connect only one pad'),
                'model':t('Несовместимая модель','Incompatible model'),
                'conflict':t('Назначения изменились. Считайте заново.','Device changed. Read again.'),
                'verify':t('Запись не подтверждена. Считайте заново.','Verification failed. Read again.')
            }.get(error,t('Ошибка USB. Проверьте доступ и кабель.','USB error. Check permissions and cable.'))
            if self.writing:
                QMessageBox.warning(self,'Knob Studio',self.status)
        else:
            if self.pending and self.plan.model != layout.model and not self.ask(t(
                    "Другая модель. Сбросить правки?", "Different model. Discard edits?")):
                self.status = t("Сохраните правки и повторите чтение", "Save changes and read again")
                self.base = Layout(self.plan.model)
                self.update_ui()
                return
            if self.plan.model != layout.model:
                self.pending = {}
                self.key = 1
            self.base = layout
            self.plan = layout.copy()
            if not self.writing:
                self.plan.update(self.pending)
            self.status = t("Считаны три слоя","Three layers loaded") if not self.writing else t("Запись завершена","Write complete")
            self.make_ui()
        self.select(*self.slot)

    def closeEvent(self,event):
        if self.installing or self.job or (self.changes() and not self.ask(self.t("Закрыть без сохранения?","Discard edits and quit?"))):
            event.ignore()
        else:
            event.accept()


if __name__ == '__main__':
    app = QApplication(sys.argv)
    app.setStyle('Fusion')
    app.setStyleSheet(STYLE)
    smoke = '--smoke' in sys.argv
    window = Studio(smoke)
    window.show()
    if smoke:
        import hid
        assert window.update_button.isHidden()
        window.update_package = updates.Package(Path('demo.zip'), 'v2.7.0', {})
        window.refresh_update_button()
        assert not window.update_button.isHidden() and '2.7.0' in window.update_button.text()
        window.select(3, 21)
        window.assign_key()
        window.append_step()
        assert len(window.plan[3,21].values) == 2
        window.base, window.plan = Layout((15,3)), Layout((15,3))
        window.make_ui()
        window.select(2, 24)
        window.assign_key()
        assert len(window.controls) == 24 and (2,24) in window.plan
        presets = window.preset_button()
        groups = presets.menu().actions()
        mac, win = [item.menu() for item in groups]
        mac.actions()[0].trigger()
        assert window.plan[2,24] == Action(1, (0x82c,))
        windows_actions = win.actions()
        pinned = windows_actions[0].menu()
        for i, item in enumerate(pinned.actions()):
            item.trigger()
            assert window.plan[2,24] == Action(1, (0x81e+i,))
        assert len(pinned.actions()) == 10
        window.plan[1,0] = Action(8, (0x31,))
        window.ask = lambda text: False
        window.copy_layer(1)
        assert (1,24) not in window.plan and window.layer == 2
        window.ask = lambda text: True
        window.copy_layer(1)
        assert window.plan[1,24] == window.plan[2,24] and window.layer == 1
        assert window.plan[1,0] == Action(8, (0x31,)) and not window.base
        assert load_profile(dump_profile(window.plan)) == window.plan
        app.processEvents()
        sys.exit(0)
    sys.exit(app.exec())
