"""Check a self-contained WPF MSIX without installing it."""
import sys
from zipfile import ZipFile
from xml.etree import ElementTree as ET

with ZipFile(sys.argv[1]) as archive:
    files = {name.replace("\\", "/") for name in archive.namelist()}
    manifest = ET.fromstring(archive.read("AppxManifest.xml"))
    application = manifest.find(".//{*}Application")
    assert application.attrib["Executable"] in files, "Missing entry point"
    assert not any("WindowsAppRuntime" in x.get("Name", "")
                   for x in manifest.findall(".//{*}PackageDependency"))
    for element in manifest.iter():
        for value in [element.text or "", *element.attrib.values()]:
            if value.endswith(".png"):
                assert value.replace("\\", "/") in files, value
    assert archive.testzip() is None
    print("MSIX layout OK", manifest.find("{*}Identity").attrib["Version"])
