"""Defender receipt and frozen inventory checks, with inert data only."""
import hashlib
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'deploy'))
from release_protection import assert_clean, verify_inventory


class ProtectionTests(unittest.TestCase):
    stage = Path('verified/releases/v1.2.63')

    def result(self, text):
        return dict(exitCode=0, active=True, completed=True, alerts=[], scanId='fixture', output=text)

    def test_clean_custom_scan(self):
        assert_clean(self.stage, self.result(
            f'Scan starting...\r\nScan finished.\r\nScanning {self.stage} found no threats.\r\n'))

    def test_remediation_is_not_a_clean_scan(self):
        log = f'Scan starting...\nScan finished.\nScanning {self.stage} found 1 threats.\nCleaning started...\nCleaning finished.'
        with self.assertRaisesRegex(RuntimeError, 'Defender'):
            assert_clean(self.stage, self.result(log))

    def test_partial_report_is_not_a_clean_scan(self):
        valid = self.result(f'Scanning {self.stage} found no threats.')
        for field in valid:
            with self.subTest(field=field), self.assertRaisesRegex(RuntimeError, 'Defender'):
                assert_clean(self.stage, {k:v for k,v in valid.items() if k != field})

    def test_missing_or_rewritten_packages_fail_even_with_same_named_launcher_stub(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            package = root / 'portable.zip'
            package.write_bytes(b'root stub only')
            for expected in ({package.name: hashlib.sha256(b'root stub and current payload').hexdigest()},
                             {package.name: hashlib.sha256(package.read_bytes()).hexdigest(), 'Setup.exe':'0'*64}):
                with self.subTest(files=list(expected)), self.assertRaisesRegex(ValueError, 'inventory'):
                    verify_inventory(root, expected)
