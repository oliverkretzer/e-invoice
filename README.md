# E-Invoice

[![CI](https://github.com/oliverkretzer/e-invoice/actions/workflows/ci.yml/badge.svg)](https://github.com/oliverkretzer/e-invoice/actions/workflows/ci.yml)

A Windows desktop app for freelancers and small businesses in Germany. It writes invoices, quotes and
e-invoices (ZUGFeRD and XRechnung), and keeps all data on your own PC.

![Writing an invoice with a live preview](docs/images/editor.png)

## Features

- **Invoices and quotes** with a live preview, either step by step or on a single page
- **E-invoices**: ZUGFeRD (PDF/A-3 with embedded XML) and XRechnung (XML), plus plain PDF and Word
- **German tax cases**: 19 / 7 / 0 % VAT, small business (§ 19 UStG), reverse charge (§ 13b UStG),
  intra-community supply, services to businesses outside the EU and tax-exempt teaching (§ 4 No. 21 UStG)
- **Issued means locked**: invoices are numbered when they are issued and can only be corrected by a cancellation
- **Payments**: QR code for banking apps, overdue list, payment reminders with fees
- **Time tracking** by customer and project, billed per customer with one click
- **Recurring invoices** that show up as drafts when they are due
- **AI input (optional)**: describe an invoice in your own words, typed or dictated in German
- **Excel export** per year: invoices, payments received and VAT per month and quarter
- **Automatic daily backup**, and restore
- **Updates** from GitHub releases, installed when you say so
- **English and German UI** that follows the Windows language, light and dark. The documents themselves are in German.

| Overview | Time tracking |
| --- | --- |
| ![Overview](docs/images/overview.png) | ![Time tracking](docs/images/hours.png) |
| **Issued invoice** | **Dark mode** |
| ![Issued invoice](docs/images/invoice.png) | ![German UI in dark mode](docs/images/dark.png) |

## Install

Download `EInvoice.exe` from the [latest release](https://github.com/oliverkretzer/e-invoice/releases/latest) and run it.
It is a single file for 64-bit Windows; there is no installer and .NET is not required.
The app looks for new versions on startup and offers to install them.
The file is not code-signed, so Windows SmartScreen may show a warning on the first start.

## Data and privacy

| What | Where |
| --- | --- |
| Database and settings | `%LocalAppData%\EInvoice` |
| Finished documents | `%UserProfile%\Invoice\My Invoices`, can be changed in the settings |
| Automatic backups | `%UserProfile%\Invoice\Backup`, can be changed in the settings. They are not encrypted. |

Everything works offline, except for these optional features:

- **Update check** asks GitHub for the latest version on startup. It sends no data about you or your invoices, and you can
  turn it off in the settings. Updates are only installed if they are signed with the key of the maintainer.
- **AI input** needs your own Google Gemini API key, which is stored encrypted with Windows DPAPI. Your text, the current
  draft, customer names with their city and your articles are sent to Google. The AI only fills in the draft; the app
  calculates all amounts and taxes itself, and you decide when to issue.
- **Dictation** downloads a Whisper speech model (about 190 MB) once. After that, recognition runs on your PC.

## Development

Requires Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```sh
dotnet build
dotnet test
dotnet run --project src/EInvoice.Desktop
```

Set `EINVOICE_DATA` to a folder of your choice to keep test data apart from your real data.

The code is split into a UI-independent core and the WPF app. See [docs/architecture.md](docs/architecture.md).

### Release

Pushing a version tag builds the EXE and attaches it to a draft release. When the workflow has finished, the script checks
that the file was built from this commit, signs it with the private update key and publishes the release:

```sh
git tag v1.2.3
git push origin v1.2.3
tools/sign-release.sh v1.2.3
```

To build the same file locally:

```sh
dotnet publish src/EInvoice.Desktop -c Release -p:PublishSingleFile=true -o dist
```

### Validating e-invoices

Every push and every release is checked with the official [KoSIT validator](https://github.com/itplr-kosit/validator) and
[Mustang](https://www.mustangproject.org/). To do the same locally, with Java installed and in Git Bash:

```sh
mkdir samples
EINVOICE_SAMPLES="$PWD/samples" dotnet test
tools/get-validators.sh validators
tools/validate.sh samples validators
```

## Disclaimer

This is a private project and not tax or legal advice. Check your invoices, and ask a tax adviser if in doubt.

## License

[MIT](LICENSE). The app uses [QuestPDF](https://www.questpdf.com/license/) under its Community license, which has its own
conditions for larger companies.
