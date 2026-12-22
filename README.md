# Doctor appointment system

Patients pick a doctor, see the free times, book one, and get a confirmation email.

## What works now

- Free slots worked out from working hours, leave and existing bookings
- Instant booking; the database refuses two active bookings for the same doctor and time
- Confirmation, reminder (24 hours before) and cancellation emails, with retries
- A private link for the patient to view or cancel the booking

## Not built yet

- Login, and the doctor and admin screens. **Do not put this on the public internet with real patient data before login is added**: anyone can currently book under any name or email.
- Rescheduling
- Azure resources and deployment

## Run it on your computer

You need the .NET 9 SDK, Node.js 18 or later, and SQL Server LocalDB (included with Visual Studio).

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

Open http://localhost:5173. The first run creates the `DoctorAppointment` database with one demo doctor.
Emails are not really sent in development: they are saved as text files in `src/api/sent-emails`.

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
| `.github/workflows` | Build and tests on every pull request |

## Settings outside development

| Setting | Meaning |
|---|---|
| `ConnectionStrings__Default` | Azure SQL connection string |
| `Clinic__WebsiteUrl` | Public website address, used in email links |
| `Email__AcsEndpoint` | Azure Communication Services endpoint |
| `Email__SenderAddress` | Verified sender address |

Keep real values out of this repository. The API signs in to the email service with its managed identity.
Database migrations run automatically only in development.

## Changing the database

Edit the classes in `src/api/Data`, then:

```powershell
dotnet tool restore
dotnet ef migrations add DescribeYourChange --project src/api
```
