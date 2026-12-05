# My Freezer · Můj mrazák · Η κατάψυξή μου

See what’s in your freezer, which drawer holds it and which pack you’ve already opened. Two Windows PCs can share one inventory, and each person can use English, Greek or Czech.

[![Download for Windows · 2.0 FINAL ZIP](https://img.shields.io/badge/Download_for_Windows-2.0_FINAL_ZIP-086862?style=for-the-badge)](https://github.com/DimitrisLai/My-Refrigarator/releases/download/v2.0/Muj_Mrazak_Windows_2_0.zip)

[![Windows build · passed](https://img.shields.io/badge/Windows_build-passed-237647?style=flat-square)](https://github.com/DimitrisLai/My-Refrigarator/actions/runs/47389634347/job/145239198596#step:3:1)
[![Inventory tests · passed](https://img.shields.io/badge/Inventory_tests-passed-237647?style=flat-square)](https://github.com/DimitrisLai/My-Refrigarator/actions/runs/47389634347/job/145239198596#step:4:1)
[![ZIP and manuals · passed](https://img.shields.io/badge/ZIP_and_manuals-passed-237647?style=flat-square)](https://github.com/DimitrisLai/My-Refrigarator/actions/runs/47389634347/job/145239198596#step:5:1)
[![Download SHA-256 · verified](https://img.shields.io/badge/Download_SHA--256-verified-237647?style=flat-square)](https://github.com/DimitrisLai/My-Refrigarator/actions/runs/47389634347/job/145239455769#step:4:1)

[Release notes and checksum](https://github.com/DimitrisLai/My-Refrigarator/releases/tag/v2.0) · [User manuals](#user-manuals) · [What passed](#windows-release-checks)

**2.0 is the final version.** A future update will be considered only if a serious bug is found or a new feature would make a substantial difference in everyday use.

## Start or update

1. Close the app on both PCs. For an upgrade, keep a separate copy of your existing **mrazak.dat**.
2. Extract the entire Windows ZIP into the shared app folder. Start **Mrazak.exe** on both PCs from that same location. A fresh installation starts with three drawers. Version 2.0 reads inventories from 1.9 and earlier.
3. Both users need write access to the same Windows share or NAS folder. Inventory changes appear on the other PC after about three seconds. Two independent cloud-synced copies do not share the file lock.

## What's new in 2.0

| Feature | At home |
| --- | --- |
| Open one pack | Click **Opened** on three closed bags of peas. The drawer now lists two closed bags and one open bag. Use **−1 pack** on the open row when it is empty. |
| What to take out today? | See up to five rows from across all drawers. Past-date items are labelled for checking, followed by opened packs and the earliest remaining dates. Each row shows the drawer. |
| Backup preview and restore | On the first change each day, the app takes a copy of the previous inventory. Keep the seven most recent change days. Preview a date before restoring it for both PCs. **Before last restore** provides a separate way back. |

## User manuals

Three printable, offline guides are included in the ZIP.

| Česky | Ελληνικά | English |
| --- | --- | --- |
| [Uživatelská příručka (PDF)](Manuals/Cesky.pdf) | [Εγχειρίδιο χρήσης (PDF)](Manuals/Ellinika.pdf) | [User guide (PDF)](Manuals/English.pdf) |

## Windows release checks

Version 2.0 FINAL passed the Windows checks listed below. The packaged executable also passed after extracting the ZIP. [View the Windows run for the published ZIP](https://github.com/DimitrisLai/My-Refrigarator/actions/runs/47389634347).

| Area | What the checks exercise |
| --- | --- |
| Upgrade and shared access | Legacy quantities/categories, 1.9 drawer names and numbers, concurrent writes, non-empty drawer protection |
| Inventory and interface | Add three packs with one open, open and consume via the grid, copy a batch, undo after a concurrent edit, language strings |
| Dates and daily suggestions | Input formats, leap dates, calculated dates, 30-day filter, top-five ordering, empty inventory |
| Recovery | Original bytes before the first daily change, retention of seven days, preview contents, stale preview and pending confirmation rejection, restore and rollback, invalid backup handling |
| Distribution | Windows compilation, three PDFs in the ZIP, extracted EXE self-test, downloadable release ZIP and SHA-256 verification |

To run the inventory self-test locally, launch `Mrazak.exe --overit` from the extracted folder. It uses a disposable test inventory. The Windows workflow also exercises the form and grid. For a source build, run **Instalovat.cmd** on Windows 10 or 11 with .NET Framework 4.x.

## Everyday controls

Search by product name or category across all drawers. Use **Due soon** to show past-due dates and the next 30 days. Click a name or date heading to sort. **Copy** prepares one closed pack as a new batch. **Undo** is available for 15 seconds after using or deleting a pack. Give drawers names, add new ones with **+**, or use **−** on an empty drawer.

The **From fridge** flag adds three calendar months to the label date for household tracking. The displayed date is a planning preference. Follow the product label and storage instructions.

## License

[MIT](LICENSE)
