import sys
import xml.etree.ElementTree as ET

_, report = sys.argv
root = ET.parse(report)
for name in ("DoorSense", "DoorSense.Tests"):
    package = root.find(f"./packages/package[@name='{name}']")
    if package is None:
        sys.exit(f"{name} missing from {report}")
    print(f"{name}: lines {float(package.attrib['line-rate']):.1%}, "
          f"branches {float(package.attrib['branch-rate']):.1%}")
