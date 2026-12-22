# Doctor appointment system

Patients choose a hospital visit or an online consultation, pick a doctor, book a free time, and get a confirmation email.

## What works now

- Hospital website: home page, departments, doctor search and hospital locations
- Hospital visits: choose a department and doctor, and optionally narrow by city
- Online consultations: choose any doctor from any city
- Free times in green and booked times in red, worked out from working hours, leave and existing bookings
- Instant booking; the database refuses two active bookings for the same doctor and time
- Confirmation, reminder (24 hours before) and cancellation emails, with retries
- Staff login at `/#/admin`. Patients book without a login. Staff can:
  - see all bookings, cancel upcoming ones, and delete those where the patient did not come
  - book walk-in patients, with or without an email address
  - onboard, edit and offboard doctors, including new departments and cities
- A private link for the patient to view or cancel the booking

## Not built yet

- Doctor login, and a screen for doctors' leave days
- Checking that a patient's phone or email is really theirs. Anyone can currently book under any name or email, so add this (for example an OTP) before going live
- Rescheduling
- Video calls: online bookings are recorded, but staff must send the joining details themselves

## Run it on your computer

You need the .NET 10 SDK, Node.js 18 or later, and SQL Server LocalDB (included with Visual Studio).

Terminal 1, from the project folder:

```powershell
dotnet run --project src/api
```

Terminal 2:

```powershell
cd src/web
npm install
npm run dev
```

Open http://localhost:5173. The first run creates the `DoctorAppointment` database with sample data: 10 cities and 20 doctors
(see `src/api/Data/DemoData.cs`).
Emails are not really sent in development: they are saved as text files in `src/api/sent-emails`.

## Change the website

| To change | Edit |
|---|---|
| Hospital name | `Clinic:Name` in `src/api/appsettings.json`, then restart the API |
| Colours | The list at the top of `src/web/src/styles.css` |
| Department descriptions and icons | `src/web/src/departments.ts` |
| Home page text | `src/web/src/HomePage.tsx` |

## Add an admin or change a password

```powershell
dotnet run --project src/api -- add-admin NAME
```

It asks for the password (at least 8 characters). Only a one-way hash is stored in the database.
Never put passwords in the code. Running it again for the same name changes the password and unlocks the account.
Five wrong passwords lock an account for 15 minutes. Stop the API first if it is running from the same folder.

## Run the tests

```powershell
dotnet test
```

Tests use their own temporary database and delete it afterwards.

## Folders

| Folder | Contents |
|---|---|
| `src/api` | .NET API, database and email sending |
| `src/web` | React website |
| `tests/api` | API tests |
| `infra` | Azure resources and database setup |
| `.github/workflows` | Build, tests and deployment |

## Settings outside development

| Setting | Meaning |
|---|---|
| `ConnectionStrings__Default` | Azure SQL connection string |
| `Database__MigrateOnStartup` | `true` creates and updates the tables when the app starts |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true` in Azure, so the app knows that visitors use HTTPS |
| `APPLICATIONINSIGHTS_CONNECTION_STRING` | Optional: sends errors and performance data to Application Insights |
| `Clinic__WebsiteUrl` | Public website address, used in email links |
| `Email__AcsEndpoint` | Azure Communication Services endpoint |
| `Email__SenderAddress` | Verified sender address |

Keep real values out of this repository. The API signs in to the email service with its managed identity.
Database migrations run automatically in development, and elsewhere only with `Database__MigrateOnStartup`.

## Deploy to Azure

One App Service runs both the website and the API. The Terraform files in `infra` create every resource.
You need Terraform 1.9 or later, the Azure CLI and the Owner role. A Contributor can create everything except the two role
assignments: set `create_role_assignments = false`, and apply again with `true` once you are an Owner.

Copy `infra/terraform.tfvars.example` to `infra/terraform.tfvars`, fill it in, then:

```powershell
az login
terraform -chdir=infra init
terraform -chdir=infra plan -out main.tfplan
terraform -chdir=infra apply main.tfplan
```

`plan` only shows what would be created. Keep `infra/terraform.tfstate` safe and private: Terraform needs it for later changes,
and it contains access keys. `terraform destroy` deletes everything, including the database with all bookings.

After creating the resources, signed in as the database administrator, let the website use the database and add the staff logins:

```powershell
powershell -ExecutionPolicy Bypass -File infra/setup-database.ps1 -Name WEBSITE-NAME -Admins NAME1,NAME2
```

Then add these to the GitHub repository (Settings, Secrets and variables, Actions); `terraform -chdir=infra output` shows the values. Until the variable exists, nothing is deployed.

| Kind | Name | Value |
|---|---|---|
| Secret | `AZURE_CLIENT_ID` | Client ID of the `WEBSITE-NAME-github` identity |
| Secret | `AZURE_TENANT_ID` | Azure tenant ID |
| Secret | `AZURE_SUBSCRIPTION_ID` | Azure subscription ID |
| Variable | `AZURE_WEBAPP_NAME` | Website name |

Every push to `main` then runs the tests and deploys.

## Changing the database

Edit the classes in `src/api/Data`, then:

```powershell
dotnet tool restore
dotnet ef migrations add DescribeYourChange --project src/api
```
