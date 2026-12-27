# Architecture

```
src/EInvoice.Core       Billing rules, exports, storage and assistant. No UI, runs on any platform.
src/EInvoice.Desktop    WPF app for Windows.
tests/                  xUnit tests for both projects.
tools/                  E-invoice validation and icon generation.
```

## Core

| Folder | Responsibility |
| --- | --- |
| `Models` | Company, customer, document, job, time entry, series |
| `Billing` | Issue, cancel, correct, remind, bill hours; tax rules, validation, payments and VAT per month |
| `Export` | PDF and ZUGFeRD (QuestPDF), XRechnung (ZUGFeRD-csharp), Word and Excel (Open XML) |
| `Assistant` | Turns free text into a proposal (Google Gemini) and applies it to a draft |
| `Storage` | SQLite database, daily backup |
| `Formatting` | German numbers and dates, units, countries, number patterns |

`BillingService` is the entry point for everything that happens to a document.

### Rules worth knowing

- **Issued documents are immutable.** `Store.Save` rejects any change except payment status and reminders. Mistakes are
  corrected with a cancellation invoice.
- **Numbers have no gaps.** A number is taken in the same transaction that issues the document. If the export fails, the
  number is released again.
- **Issued files are archived.** The exact bytes are kept in the database, so a later export returns the same file.
- **Drafts follow the customer.** `BillingService.SaveCustomer` passes changes on to open drafts, except for fields that were
  changed in the draft itself.
- **The AI never calculates.** It returns quantities and prices, which `ProposalApplier` writes into the draft.

### Storage

Objects are stored as JSON in SQLite (`items` and `docs`), with a unique index on document numbers. The data of one business
easily fits into memory, so a relational schema would add migrations without a benefit.

`Store.SchemaVersion` is stored in the file. The app refuses data and backups of a newer version, so increase it whenever
older versions could not read the data or would lose a part of it when saving.

## Desktop

`MainWindow` is the shell: it shows one view at a time, asks questions in a dialog layer and shows toasts. The views use
code-behind with data binding to the core models. The app is small enough that a separate view model layer would mostly
forward calls.

`EditorView` is split by concern: the document itself, the steps of the simple mode, and the assistant.

### Updates

`Updater` compares the version with the latest GitHub release. The first click on the update button downloads the new EXE next to
the current one and verifies it, the second click swaps the files and restarts. Download addresses are built from
the version number, so an answer cannot point to another server. The version and the hash of the EXE are
signed with a key that is not stored on GitHub (`ReleaseSignature`), so access to the repository is not enough to publish an
update that the app accepts.

## Texts

All texts live in `.resx` files, and MSBuild generates a class with one property per text (see `Directory.Build.targets`).

| File | Language |
| --- | --- |
| `Core/Resources/GermanTexts.resx` | Always German: everything printed on documents |
| `Core/Resources/Messages.resx` | English and German: validation and error messages |
| `Desktop/Resources/Strings.resx` | English and German: user interface |

A test fails if a translation or a placeholder is missing.

## Out of scope

Partial payments, multi-user databases, sending e-mails directly, DATEV export and receiving e-invoices.
