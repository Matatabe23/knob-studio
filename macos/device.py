"""USB protocol and the portable .knob format. No system-wide input hooks."""
from dataclasses import dataclass
import time
import re

DEFAULT = (12, 2)


def controls(model):
    keys, knobs = model
    require(1 <= keys <= 15 and 0 <= knobs <= 3, 'model')
    return (*range(1, keys+1), *range(16, 16+3*knobs))


class Layout(dict):
    def __init__(self, model=DEFAULT, data=()):
        super().__init__(data)
        self.model = model
        self.ids = controls(model)

    def copy(self):
        return Layout(self.model, self)


IDS = tuple(range(1, 25))
SLOTS = [(layer, key) for layer in (1, 2, 3) for key in (*range(1, 13), *range(16, 22))]
MEDIA = (233, 234, 226, 205, 182, 181, 183, 111, 112, 402, 404, 394,
         547, 548, 549, 551, 338, 339, 340, 341)
MOUSE = (1, 2, 4, 256, 512, 0x1100, 0x1200, 0x2100, 0x2200, 0x4100, 0x4200)


class DeviceError(Exception):
    pass


def require(condition, reason="invalid"):
    if not condition:
        raise DeviceError(reason)


@dataclass(frozen=True)
class Action:
    kind: int
    values: tuple
    delay: int = 0

    def validate(self, slot):
        layer, key = slot
        require(layer in (1, 2, 3) and key in (0, *IDS) and self.values)
        k = self.values[0]
        if key == 0:
            require(self.kind == 8 and len(self.values) == 1 and self.delay == 0)
            require(k in (0, 5) or (1 <= k >> 4 <= 7 and 1 <= (k & 15) <= 4))
        elif self.kind == 1:
            require(len(self.values) <= 18 and 0 <= self.delay <= 6000)
            for x in self.values:
                require(0 <= x <= 65535 and ((x & 255) == 0 or 4 <= (x & 255) <= 115))
                require(x or len(self.values) == 1)
        else:
            require(self.delay == 0 and len(self.values) == 1)
            require((self.kind == 2 and k in (0, *MEDIA)) or
                    (self.kind == 3 and k in MOUSE))

    def packet(self, slot):
        self.validate(slot)
        layer, key = slot
        out = bytearray(65)
        out[:5] = bytes([3, 253 if key else 254, key or 176, layer, self.kind])
        out[5:7] = self.delay.to_bytes(2, 'little')
        out[10] = 1
        k = self.values[0]
        if self.kind == 1:
            out[10] = 0 if len(self.values) == 1 and k & 255 == 0 else len(self.values)
            for i, v in enumerate(self.values):
                out[11 + i*2:13 + i*2] = v.to_bytes(2, 'big')
        elif self.kind == 2:
            out[10] = 2
            out[11:13] = k.to_bytes(2, 'little')
        elif self.kind == 3:
            out[11], out[12] = k >> 12, k & 255
            out[15] = 255 if k & 512 else (k >> 8) & 1
        else:
            out[12] = k
        return bytes(out)

    @staticmethod
    def decode(data):
        kind = data[4]
        if kind == 1 and data[10] <= 20:
            keys = tuple(int.from_bytes(data[i:i+2], 'big')
                         for i in range(11, 11+2*max(1, data[10]), 2) if any(data[i:i+2]))
            return Action(1, keys or (0,), int.from_bytes(data[5:7], 'little'))
        if kind == 2:
            return Action(2, (int.from_bytes(data[11:13], 'little'),))
        if kind == 3 and not any(data[13:15]) and data[15] in (0, 1, 255):
            wheel = 512 if data[15] == 255 else data[15]*256
            return Action(3, (data[11]*4096 + data[12] + wheel,))
        return Action(0, tuple(data[4:]))


def load_profile(text):
    lines = text.lstrip('\ufeff').splitlines()
    require(2 <= len(lines) <= 76)
    match = re.fullmatch(r'KnobStudio ([1-9]|1[0-5])\+([0-3]) v1', lines[0])
    require(match)
    result = Layout(tuple(map(int, match.groups())))
    for line in lines[1:]:
        fields = line.split()
        require(5 <= len(fields) <= 22 and all(s.isdecimal() and len(s) <= 5 for s in fields))
        layer, key, kind, delay, *codes = map(int, fields)
        slot = layer, key
        require(slot not in result and (not key or key in result.ids))
        result[slot] = Action(kind, tuple(codes), delay)
        result[slot].validate(slot)
    return result


def dump_profile(layout):
    require(layout)
    model = getattr(layout, 'model', DEFAULT)
    ids = controls(model)
    lines = [f"KnobStudio {model[0]}+{model[1]} v1"]
    for slot, act in sorted(layout.items()):
        require(not slot[1] or slot[1] in ids)
        act.validate(slot)
        lines.append(' '.join(map(str, (*slot, act.kind, act.delay, *act.values))))
    return '\n'.join(lines) + '\n'


class Pad:
    def __init__(self, handle):
        self.handle = handle

    def send(self, message):
        packet = bytes(message).ljust(65, b'\0')
        require(len(packet) == 65 and self.handle.write(packet) == 65, "usb")

    def receive(self):
        message = bytes(self.handle.read(65, 900))
        require(len(message) == 65 and message[0] == 3, "usb")
        return message

    def read(self):
        self.send([3, 251, 251, 251])
        version = self.receive()
        require(version[1] == 251 and version[4] <= 9, "model")
        layout = Layout((version[2], version[3]))
        for layer in (1, 2, 3):
            self.send([3, 250, 15, 3, layer])
            for _ in range(24):
                msg = self.receive()
                require(msg[1] == 250 and msg[3] == layer, "usb")
                if msg[2] in layout.ids:
                    slot = layer, msg[2]
                    require(slot not in layout, "usb")
                    layout[slot] = Action.decode(msg)
        require(len(layout) == 3*len(layout.ids), "usb")
        return layout

    def write(self, baseline, layout):
        changes = {slot: act for slot, act in layout.items() if act != baseline.get(slot)}
        before = self.read()
        require(before.model == baseline.model == getattr(layout, 'model', DEFAULT), 'model')
        packets = []
        for slot, act in sorted(changes.items()):
            if slot[1]:
                require(slot in baseline and baseline[slot] == before.get(slot), "conflict")
            packets.append((slot[0], act.packet(slot)))
        for layer in (1, 2, 3):
            batch = [p for l, p in packets if l == layer]
            if batch:
                for p in batch:
                    self.send(p)
                    time.sleep(.01)
                self.send([3, 253, 254, 255])
                time.sleep(.25)
        actual = self.read()
        require(actual.model == before.model, "verify")
        for slot, act in changes.items():
            if slot[1]:
                require(actual.get(slot) == act, "verify")
        actual.update({s: a for s, a in layout.items() if s[1] == 0})
        return actual


def communicate(baseline=None, layout=None):
    import hid
    candidates = [i for i in hid.enumerate(0x1189, 0x8840)
                  if i['usage_page'] == 0xff00 and i['usage'] == 1]
    require(len(candidates) == 1, "multiple" if candidates else "missing")
    handle = hid.device()
    handle.open_path(candidates[0]['path'])
    try:
        dev = Pad(handle)
        return dev.read() if layout is None else dev.write(baseline, layout)
    finally:
        handle.close()
