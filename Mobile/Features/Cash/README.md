# Cash screens

F01 totals, F02 creation, F03 balance changes, F04 location/PIN, F05 access management.

These are live API-backed pages, separate from the screen-preview store. See [cash behavior, storage and tests](../../docs/cash.md).

The overview and creation forms have individual XAML/code-behind pairs. The remaining pages reuse the native form components; masked PIN entry is in `Components/Native/CashPinEntry.cs`. No PIN-sharing action is provided.
