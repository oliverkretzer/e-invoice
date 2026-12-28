# Hours as folders: design

**Why:** The hours tab should be easier to use and more intuitive: customer, then project, then hours.
Approved on 2026-12-27.

## Approaches

| Approach | Trade-off |
| --- | --- |
| **Chosen: tree on the left, hours on the right** | Overview stays visible and changing the project takes one click. The list of hours is narrower. |
| One list that expands | Closest to a folder tree, but gets long with many entries |
| Open one level at a time | Tidy, but more clicks for every change of project |

## Decided by the user

- Three levels: customer, project, hours. Layout as in the chosen approach.
- Folders and projects show a description below their name.

## Decisions

| Topic | Decision |
| --- | --- |
| Descriptions | Customer: number of projects and open hours. Project: activity and rate, e.g. "Programmierung, 80,00 € je Std." Open amount on the right of both. |
| Tree | "All hours" on top, then the customers that have projects. All folders are always expanded. It replaces the panels "Still to be billed" and "Jobs". |
| Right side | Project: form to record hours, then its entries. Customer: entries of all its projects. "All hours": entries of all customers. Grouped by month with totals. |
| Recording | Only in a project, so the project does not have to be chosen in the form. Date and focus stay for the next entry. |
| Start | Opens the project used last, otherwise the first one that is not closed. |
| Billing | The coloured button "Bill everything" on a customer or "Bill" on a project opens the existing dialog; on a project only that project is ticked. Ticking single entries stays, also across projects of one customer. A line above the entries explains it. |
| New project | On top, and in each folder with the customer already filled in. New customers are still created in that dialog. |
| Closed projects | Hidden under "Open", greyed out under "Billed" and "All". A closed project with open hours stays visible. |
| Wording | "Projekt"/"project" instead of "Auftrag"/"job" in the interface. The code keeps `Job`. |

## Not included

No change to the database, to invoices or to the way hours are calculated. No nested projects, no drag and drop.
