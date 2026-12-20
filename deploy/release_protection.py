"""Pre-publication checks for the authenticated, separate Velopack mirror."""
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import subprocess


def scan_mirror(stage, source, *, review_since=None):
    command = ['powershell.exe', '-NoProfile', '-NonInteractive', '-File',
               str(Path(__file__).with_name('Scan-ReleaseMirror.ps1').resolve()),
               '-Stage', str(stage), '-Source', str(source)]
    if review_since is not None:
        command.extend(['-ReviewSince', str(review_since)])
    process = subprocess.run(command, capture_output=True, encoding='utf-8-sig',
                             errors='replace', timeout=900)
    if process.returncode:
        raise RuntimeError('Defender verification failed: ' + process.stderr.strip()[:1200])
    return json.loads(process.stdout)


def completed_without_alerts(report):
    return (report.get('active') is True and report.get('completed') is True
            and bool(report.get('scanId')) and report.get('alerts') == [])


def assert_clean(stage, report):
    # MpCmdRun can exit 0 after it found and remediated threats. Require the
    # explicit clean result for THIS directory and a matching scan end event.
    result = f'Scanning {stage} found no threats.'
    lines = [line.strip() for line in report.get('output', '').splitlines() if line.strip()]
    if (report.get('exitCode') != 0 or not completed_without_alerts(report)
            or not lines or lines[-1] != result
            or any(line not in ('Scan starting...', 'Scan finished.') for line in lines[:-1])):
        raise RuntimeError('Defender did not confirm a clean release scan. Check the Defender receipt.')


def verify_inventory(directory, expected):
    actual = {}
    for path in directory.iterdir():
        if not path.is_file() or path.is_symlink() or path.name not in expected:
            raise ValueError('Unexpected release inventory entry: ' + path.name)
        with path.open('rb') as stream:
            actual[path.name] = hashlib.file_digest(stream, 'sha256').hexdigest()
    if actual != expected:
        raise ValueError('Release inventory changed after verification: ' + str(directory))


def protect_release(stage, source, expected, evidence):
    """Scan only the temporary mirror. Never authorize a changed source or mirror."""
    stage, source = stage.resolve(), Path(source).resolve()
    receipt = {'status': 'blocked', 'sha256': expected, 'started': datetime.now(timezone.utc).isoformat()}
    try:
        if (stage.parent.name != 'releases' or stage.parent.parent.name != 'verified'
                or stage == source or stage.is_relative_to(source) or source.is_relative_to(stage)
                or any((stage / name).samefile(source / name) for name in expected)):
            raise ValueError('Defender requires a separate publication mirror')
        scan = scan_mirror(stage, source)
        receipt['scan'] = scan
        assert_clean(stage, scan)
        if type(scan.get('checkpoint')) is not int or scan['checkpoint'] <= 0:
            raise RuntimeError('Missing Defender journal checkpoint')
        for directory in (stage, source):
            verify_inventory(directory, expected)
        receipt['status'] = 'passed'
        return scan
    except Exception as exc:
        receipt['error'] = str(exc)
        raise
    finally:
        receipt['finished'] = datetime.now(timezone.utc).isoformat()
        evidence.parent.mkdir(parents=True, exist_ok=True)
        evidence.with_suffix('.defender.json').write_text(
            json.dumps(receipt, ensure_ascii=False, indent=2), encoding='utf-8')


def confirm_before_promotion(stage, source, expected, scan, receipt):
    """Check for real-time events during staging without rescanning or publishing."""
    stage, source = stage.resolve(), Path(source).resolve()
    for directory in (stage, source):
        verify_inventory(directory, expected)
    latest = scan_mirror(stage, source, review_since=scan['checkpoint'])
    receipt['defender_review'] = latest
    if (not completed_without_alerts(latest) or latest['scanId'] != scan['scanId']
            or latest.get('checkpoint') != scan['checkpoint']):
        raise RuntimeError('Defender reported an alert or an incomplete journal before promotion')
