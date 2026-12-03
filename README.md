# My Freezer · Můj mrazák · Η κατάψυξή μου

A Windows desktop freezer inventory for a household. Each person can use Czech, English or Greek and choose a light or dark theme while working with the same inventory.

## Install or update

Download the Windows ZIP from [Releases](https://github.com/DimitrisLai/My-Refrigarator/releases). Close the application on both computers before updating. Extract the package into the existing shared folder and open **Mrazak.exe**. To compile from source instead, run **Instalovat.cmd** on Windows 10 or 11 with .NET Framework 4.x. Both users need write access to the same network folder. Keep a backup of **mrazak.dat** before updating, and run the same app version on both computers.

## Drawers and items

Start with three drawers. Click **+** above the drawers to add one, or **−** in the header of a specific drawer to remove it. Both actions require confirmation. A drawer containing any item will stay in place, even when filters hide all its contents. Move or use those items first. Drawer numbers stay stable. A removed number is not reused.

Each item has a quantity, optional category, date, opened flag and an optional “from fridge” flag. The latter adds three calendar months to the app's calculated use-by date. The due-soon filter uses that date. Click the item or date headers to sort each drawer. Use the **−1** button on an item to consume one pack.

## Shared storage

Inventory and drawer changes use an exclusive lock and an atomic file replacement. Both computers should open the same network copy. File-sync services that keep a local copy on each computer do not provide a shared lock. Preferences are local to each Windows user.

## License

MIT. See [LICENSE](LICENSE).

### Changes in version 1.9

* **Undo** appears for 15 seconds after using one pack or deleting an item. It reverses your most recent removal. Restoring one pack preserves concurrent edits. Restoring a deleted row requires its original drawer to still exist.
* Choose **Rename** on a drawer to give it an optional name. Both computers see the name. Save a blank name to show just the drawer number.
* **Copy** opens a new batch in the entry form with one unopened pack. The name, category, drawer, label date and fridge flag are prefilled. Change the date and press **Add**.
