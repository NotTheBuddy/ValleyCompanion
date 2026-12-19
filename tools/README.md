# SMAPI release ZIP checker

Check a mod before uploading it. Requires Python 3.10 or newer and uses only the standard library. No game installation is needed.

~~~sh
python check_mod_zip.py release.zip
python check_mod_zip.py --json release.zip
python -m unittest -v
~~~

The JSON report lists `mods`, `errors` and `warnings`. Exit code 1 means a check failed. Warnings alone return 0. For example, a bundled dependency prompts a redistribution check. Installing dependencies separately is normal.

The checker reads [SMAPI manifests](https://stardewvalleywiki.com/Modding:Modder_Guide/APIs/Manifest) and Content Patcher content files in place. It checks common packaging mistakes including missing or miscapitalized files, conflicting paths and IDs, and selected game and runtime filenames. UTF-8 JSON can include a BOM, comments and trailing commas. Each JSON file has a 4 MiB limit.

Use your own build artifacts. These checks cannot establish archive safety, validate every schema or version, verify DLL behavior or replace a test launch. No ZIP entries are extracted or executed.
