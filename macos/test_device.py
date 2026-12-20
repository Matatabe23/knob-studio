import unittest
from unittest.mock import patch
from device import Action, DeviceError, Pad, SLOTS, dump_profile, load_profile


class Fake:
    model = (12, 2)

    def __init__(self):
        self.replies = []
        self.saved = {}
        self.writes = []

    def read(self, size, timeout):
        return self.replies.pop(0)

    def write(self, packet):
        if packet[1] == 251:
            self.replies.append(bytes([3, 251, *self.model]).ljust(65, b'\0'))
        elif packet[1] == 250:
            layer = packet[4]
            for key in range(24, 0, -1):
                default = bytes([3, 253, key, layer, 1, 0, 0, 0, 0, 0, 1, 0, 4])
                raw = self.saved.get((layer, key), default)
                self.replies.append((b'\x03\xfa' + raw[2:]).ljust(65, b'\0'))
        else:
            self.writes.append(packet)
            if packet[2] < 25:
                self.saved[packet[3], packet[2]] = packet
        return len(packet)


class Protocol(unittest.TestCase):
    @patch('device.time.sleep')
    def test_device(self, sleep):
        fake = Fake()
        pad = Pad(fake)
        original = pad.read()
        self.assertEqual(set(original), set(SLOTS))
        plan = dict(original)
        plan[1, 16] = Action(2, (234,))
        plan[2, 0] = Action(8, (81,))
        plan[2, 19] = Action(3, (0x1200,))
        plan[3, 12] = Action(1, (262, 281), 300)
        self.assertEqual(load_profile(dump_profile(plan)), plan)
        self.assertEqual(pad.write(original, plan), plan)
        expected = ["03fd100102000000000002ea00", "03fdfeff",
                    "03feb002080000000000010051", "03fd13020300000000000101000000ff",
                    "03fdfeff", "03fd0c03012c010000000201060119", "03fdfeff"]
        self.assertEqual(fake.writes, [bytes.fromhex(v).ljust(65, b'\0') for v in expected])
        with self.assertRaisesRegex(DeviceError, 'conflict'):
            pad.write(original, plan)
        self.assertEqual(len(fake.writes), 7)

    @patch('device.time.sleep')
    def test_models(self, sleep):
        fake = Fake()
        pad = Pad(fake)
        for keys in range(1, 16):
            for knobs in range(4):
                fake.model = keys, knobs
                base = pad.read()
                self.assertEqual(len(base), (keys+3*knobs)*3)
                plan = base.copy()
                plan[1,plan.ids[-1]] = Action(2, (233,))
                imported = load_profile(dump_profile(plan))
                self.assertEqual(imported.model, fake.model)
                self.assertEqual(pad.write(base, imported), plan)
        fake.model = 3, 1
        with self.assertRaisesRegex(DeviceError,'model'):
            pad.write(base, plan)
        fake.model = 16, 3
        with self.assertRaisesRegex(DeviceError,'model'):
            pad.read()

    def test_bad_profile(self):
        for row in ('1 13 1 0 42', '1 22 1 0 42', '0 1 1 0 42', '1 254 1 0 4', '1 2 9 0 104', '1 1 1 6100 4'):
            with self.assertRaises(DeviceError):
                load_profile("KnobStudio 12+2 v1\n" + row)


if __name__ == '__main__':
    unittest.main()
