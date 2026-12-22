"""Require a separate Cobertura report for each .NET suite."""
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

for suite, lines, branches in [('unit', 9, 30), ('integration', 95, 85)]:
    reports = list((Path(sys.argv[1]) / suite).rglob('coverage.cobertura.xml'))
    if len(reports) != 1:
        sys.exit(f'Expected one report for {suite}, found {len(reports)}')
    root = ET.parse(reports[0]).getroot()
    for metric, minimum in [('line', lines), ('branch', branches)]:
        rate = float(root.attrib[metric + '-rate']) * 100
        print(f'{suite} {metric} coverage {rate:.2f}% (minimum {minimum}%)')
        if not minimum <= rate <= 100:
            sys.exit(1)
