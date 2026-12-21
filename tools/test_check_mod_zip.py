import json
from pathlib import Path
import stat
import subprocess
import sys
import tempfile
import unittest
import warnings
import zipfile

from check_mod_zip import check


def manifest(uid="Test.One", **extras):
    obj = dict(Name="Test", Author="QA", Version="1.0", Description="Sample", UniqueID=uid)
    if "ContentPackFor" not in extras:
        obj["EntryDll"] = "Test.dll"
    return json.dumps({**obj, **extras})


class ReleaseTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.path = Path(temp.name) / "release.zip"

    def run_zip(self, *entries):
        with zipfile.ZipFile(self.path, "w") as arc, warnings.catch_warnings():
            warnings.simplefilter("ignore", UserWarning)
            for name, data in entries:
                arc.writestr(name, data)
        return check(self.path)

    def test_good_mod(self):
        data = manifest(Dependencies=[{"UniqueID": "Other.Mod", "IsRequired": False}])
        result = self.run_zip(("Test/manifest.json", data), ("Test/Test.dll", "dummy"))
        self.assertEqual(result, {"mods": ["Test.One"], "errors": [], "warnings": []})

    def test_comments_bom_and_commas(self):
        data = manifest(Description="https://example.org/},]/*example*/")
        data = "\ufeff// intro\n" + data[:-1] + ', "list":[1, /*note*/ ], // end\n}'
        result = self.run_zip(("manifest.json", data), ("Test.dll", "dummy"))
        self.assertEqual(result["errors"], [])

    def test_missing_manifest(self):
        self.assertIn("Missing manifest.json", self.run_zip(("Notes.txt", ""))["errors"])

    def test_case(self):
        result = self.run_zip(("Manifest.JSON", manifest()), ("test.dll", "dummy"))
        self.assertEqual(len(result["errors"]), 2)
        self.assertIn("Case mismatch", result["errors"][1])

    def test_missing_dll(self):
        result = self.run_zip(("mod/manifest.json", manifest()), ("elsewhere/Test.dll", "dummy"))
        self.assertEqual(result["errors"], ["Missing mod/Test.dll"])

    def test_misplaced_dll(self):
        path = "Tea/bin/Release/net6.0/Tea.dll"
        result = self.run_zip(("Tea/manifest.json", manifest(EntryDll="Tea.dll")), (path, "dummy"))
        self.assertEqual(result["errors"], [f"Missing Tea/Tea.dll (found {path})"])

    def test_ambiguous_dll(self):
        result = self.run_zip(("manifest.json", manifest()), ("Release/Test.dll", "dummy"),
                              ("Debug/Test.dll", "dummy"))
        self.assertEqual(result["errors"], ["Missing Test.dll"])

    def test_colliding_dll_paths_give_no_hint(self):
        result = self.run_zip(("Tea/manifest.json", manifest(EntryDll="Tea.dll")),
                              ("Tea/bin/Tea.dll", "dummy"), ("Tea/Bin/Tea.dll", "dummy"))
        self.assertIn("Duplicate or case collision", result["errors"][0])
        self.assertEqual(result["errors"][1], "Missing Tea/Tea.dll")

    def test_nested_mod_owns_its_dll(self):
        result = self.run_zip(("manifest.json", manifest()),
                              ("Other/manifest.json", manifest("Other.Mod")), ("Other/Test.dll", "dummy"))
        self.assertEqual(result["errors"], ["Missing Test.dll"])

    def test_nested_mod_owns_its_dll_despite_folder_case(self):
        result = self.run_zip(("manifest.json", manifest()),
                              ("Other/manifest.json", manifest("Other.Mod")), ("other/Test.dll", "dummy"))
        self.assertIn("Missing Test.dll", result["errors"])
        self.assertIn("Case mismatch: expected Other/Test.dll, found other/Test.dll", result["errors"])

    def test_other_content_pack(self):
        other = manifest(ContentPackFor={"UniqueID": "Other.Framework"})
        self.assertEqual(self.run_zip(("manifest.json", other))["errors"], [])

    def test_content_patcher(self):
        pack = manifest(ContentPackFor={"UniqueID": "Pathoschild.ContentPatcher"})
        base = ("Pack/manifest.json", pack)
        self.assertEqual(self.run_zip(base)["errors"], ["Missing Pack/content.json"])
        self.assertTrue(self.run_zip(base, ("Pack/content.json", "[]"))["errors"])
        self.assertFalse(self.run_zip(base, ("Pack/content.json", "{}"))["errors"])

    def test_bundled_dependency(self):
        data = manifest(Dependencies=[{"UniqueID": "Other.Mod"}])
        result = self.run_zip(("A/manifest.json", data), ("A/Test.dll", "dummy"),
                              ("B/manifest.json", manifest("Other.Mod")), ("B/Test.dll", "dummy"))
        self.assertFalse(result["errors"])
        self.assertIn("bundled dependency", result["warnings"][0])

    def test_duplicate_ids(self):
        result = self.run_zip(("A/manifest.json", manifest()), ("A/Test.dll", "dummy"),
                              ("B/manifest.json", manifest("TEST.ONE")), ("B/Test.dll", "dummy"))
        self.assertIn("duplicate UniqueID", result["errors"][0])

    def test_unsafe_paths(self):
        link = zipfile.ZipInfo("link")
        link.external_attr = (stat.S_IFLNK | 0o777) << 16
        backslash = zipfile.ZipInfo("placeholder")
        backslash.filename = r"a\b"  # otherwise zipfile normalizes this on Windows
        for name in ("../x", "C:/x", "/x", "a/../../b", backslash, link):
            with self.subTest(name=name):
                self.assertIn("Unsafe", self.run_zip((name, "target"))["errors"][0])

    def test_duplicate_paths(self):
        for second in ("a", "A"):
            self.assertIn("Duplicate", self.run_zip(("a", ""), (second, ""))["errors"][0])

    def test_runtime(self):
        result = self.run_zip(("Mod/Stardew Valley.dll", "dummy"))
        self.assertIn("remove bundled", result["errors"][0])

    def test_bad_metadata(self):
        for data in ("oops", b"\xff", '{"a":1,"a":2}', "[]", manifest(extra=[]).replace("[]", "[,]"),
                     manifest(Dependencies=[{}]),
                     manifest(EntryDll="../Test.dll"), manifest(EntryDll=[], ContentPackFor={})):
            with self.subTest(data=data):
                result = self.run_zip(("manifest.json", data), ("Test.dll", "dummy"))
                self.assertTrue(result["errors"])

    def test_cli_status(self):
        cmd = [sys.executable, str(Path(__file__).with_name("check_mod_zip.py")), "--json", str(self.path)]
        self.path.write_bytes(b"not a zip")
        proc = subprocess.run(cmd, capture_output=True, text=True)
        self.assertEqual(proc.returncode, 1)
        self.assertTrue(json.loads(proc.stdout)["errors"])
        self.run_zip(("manifest.json", manifest()), ("Test.dll", "dummy"))
        proc = subprocess.run(cmd, capture_output=True, text=True)
        self.assertEqual(proc.returncode, 0)
        self.assertEqual(json.loads(proc.stdout)["errors"], [])


if __name__ == "__main__":
    unittest.main()
