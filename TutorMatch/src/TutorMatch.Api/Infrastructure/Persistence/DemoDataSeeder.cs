using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using TutorMatch.Api.Domain.Common;
using TutorMatch.Api.Domain.Sessions;
using TutorMatch.Api.Domain.Students;
using TutorMatch.Api.Domain.Tutors;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Infrastructure.Security;

namespace TutorMatch.Api.Infrastructure.Persistence;

// Opt-in idempotent demo dataset for fresh cloud deployments (disabled by default in appsettings.json).
[ExcludeFromCodeCoverage]
public static class DemoDataSeeder
{
    public static void SeedIfEmpty(
        TutorMatchDbContext dbContext,
        IPasswordHasher passwordHasher,
        string demoPassword)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(passwordHasher);

        if (string.IsNullOrWhiteSpace(demoPassword) || demoPassword.Length < 8)
        {
            return;
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();
        strategy.Execute(() =>
        {
            if (dbContext.Users.Any() || dbContext.Tutors.Any())
            {
                return;
            }

            using var transaction = dbContext.Database.BeginTransaction();
            try
            {
                var passwordHash = passwordHasher.HashPassword(demoPassword);
                var baseDate = DateTime.UtcNow.Date;

                // 1. Subjects catalog
                var algorithms = new Subject("Algorithms & Data Structures", "Complexitate, grafuri, programare dinamica si structuri de date.");
                var dotnet = new Subject("C# & .NET", "Programare orientata pe obiecte, ASP.NET Core, EF Core si Clean Architecture.");
                var databases = new Subject("Databases & SQL", "Modelare relationala, SQL, tranzactii, indexare si optimizare interogari.");
                var angular = new Subject("Angular & TypeScript", "Componente standalone, RxJS, formulare reactive si aplicatii SPA.");
                var osAndC = new Subject("Operating Systems & C", "Pointeri, gestionarea memoriei, procese, thread-uri si sincronizare.");
                var math = new Subject("Calculus & Linear Algebra", "Analiza matematica, matrici, valori proprii si ecuatii diferentiale.");
                var mlPython = new Subject("Machine Learning & Python", "Python, NumPy, pandas, regresie, clasificare si retele neuronale.");
                var networks = new Subject("Computer Networks", "TCP/IP, rutare, HTTP, DNS si programare cu socket-uri.");

                var allSubjects = new[] { algorithms, dotnet, databases, angular, osAndC, math, mlPython, networks };
                dbContext.Subjects.AddRange(allSubjects);

                // 2. Tutors (+ matching User accounts so you can sign in as any tutor)
                var tutorSpecs = new (string Name, string Email, string Bio, decimal Rate, Subject[] Subjects, int DayOffset)[]
                {
                    (
                        "Andrei Popescu",
                        "andrei.popescu@tutormatch.ro",
                        "Student anul 4 Informatica, olimpic la algoritmica. Explic clar pointerii, structurile de date, grafurile si pregatirea pentru interviuri tehnice.",
                        75m,
                        [algorithms, osAndC],
                        1
                    ),
                    (
                        "Elena Ionescu",
                        "elena.ionescu@tutormatch.ro",
                        "Masteranda Inginerie Software si .NET developer. Te ajut cu proiecte ASP.NET Core, EF Core, design patterns, baze de date SQL si frontend in Angular.",
                        85m,
                        [dotnet, databases, angular],
                        1
                    ),
                    (
                        "Mihai Georgescu",
                        "mihai.georgescu@tutormatch.ro",
                        "Pasionat de matematica aplicata si inteligenta artificiala. Explic intuitiv analiza matematica, algebra liniara si bazele Machine Learning in Python.",
                        65m,
                        [math, mlPython],
                        2
                    ),
                    (
                        "Ioana Dumitrescu",
                        "ioana.dumitrescu@tutormatch.ro",
                        "Frontend engineer cu experienta pe Angular si TypeScript. Lucram practic pe componente, RxJS, arhitectura UI si integrare cu REST API-uri.",
                        60m,
                        [angular, databases],
                        2
                    ),
                    (
                        "Vlad Constantin",
                        "vlad.constantin@tutormatch.ro",
                        "Student anul 4 Calculatoare. Te pot ajuta cu laboratoarele de Sisteme de Operare, programare in C, Linux si Retele de Calculatoare (TCP/IP, socket-uri).",
                        55m,
                        [osAndC, networks],
                        3
                    ),
                    (
                        "Daria Marinescu",
                        "daria.marinescu@tutormatch.ro",
                        "Cercetator junior in Data Science. Ofer sedinte structurate pentru Python, Machine Learning, algoritmi si pregatire examene de analiza matematica.",
                        90m,
                        [mlPython, algorithms, math],
                        1
                    )
                };

                var tutors = new List<Tutor>();
                foreach (var spec in tutorSpecs)
                {
                    var id = Guid.NewGuid();
                    dbContext.Users.Add(new User(id, spec.Email, passwordHash, spec.Name, "Tutor"));

                    var tutor = new Tutor(spec.Name, spec.Email, spec.Bio, spec.Rate, id);
                    foreach (var subj in spec.Subjects)
                    {
                        tutor.AddSubject(subj);
                        subj.IncrementUsage(1);
                    }

                    // Add bookable availability windows across the next 7 days (UTC)
                    for (int d = spec.DayOffset; d <= spec.DayOffset + 5; d += 2)
                    {
                        tutor.AddAvailability(new DateRange(
                            baseDate.AddDays(d).AddHours(10),
                            baseDate.AddDays(d).AddHours(14)));
                        tutor.AddAvailability(new DateRange(
                            baseDate.AddDays(d).AddHours(16),
                            baseDate.AddDays(d).AddHours(20)));
                    }

                    tutors.Add(tutor);
                    dbContext.Tutors.Add(tutor);
                }

                // 3. Students (+ matching User accounts)
                var student1Id = Guid.NewGuid();
                var student2Id = Guid.NewGuid();

                dbContext.Users.Add(new User(student1Id, "student@tutormatch.ro", passwordHash, "Alex Munteanu", "Student"));
                dbContext.Users.Add(new User(student2Id, "maria.stan@tutormatch.ro", passwordHash, "Maria Stan", "Student"));

                var student1 = new Student(student1Id, "Alex Munteanu", "student@tutormatch.ro");
                var student2 = new Student(student2Id, "Maria Stan", "maria.stan@tutormatch.ro");
                dbContext.Students.AddRange(student1, student2);

                // 4. Past completed sessions + Ratings (so tutor cards & profiles show ratings/reviews immediately)
                var completedReviews = new (Tutor Tutor, Guid StudentId, string Subject, int DaysAgo, int Hour, int Score, string Review)[]
                {
                    (tutors[0], student1Id, "Algorithms & Data Structures", 6, 11, 5, "Explicatii super clare la pointeri si grafuri, am inteles din prima."),
                    (tutors[0], student2Id, "Operating Systems & C", 4, 15, 5, "Rabdator si foarte bine pregatit pe thread-uri si semafoare in C."),
                    (tutors[1], student1Id, "C# & .NET", 5, 14, 5, "M-a ajutat sa inteleg EF Core si Clean Architecture pentru proiectul de semestru."),
                    (tutors[1], student2Id, "Databases & SQL", 3, 17, 4, "Sedinta foarte utila pentru normalizare si interogari SQL complexe."),
                    (tutors[2], student2Id, "Calculus & Linear Algebra", 5, 10, 5, "Cel mai bun tutore pentru analiza matematica, exemple practice excelente."),
                    (tutors[3], student1Id, "Angular & TypeScript", 4, 16, 4, "Am rezolvat rapid bug-urile cu RxJS si formularele reactive."),
                    (tutors[4], student2Id, "Computer Networks", 3, 12, 5, "Am pregatit laboratorul de socket-uri TCP/UDP fara stres."),
                    (tutors[5], student1Id, "Machine Learning & Python", 2, 13, 5, "Explicatii impecabile pe regresie logistica si retele neuronale.")
                };

                foreach (var item in completedReviews)
                {
                    var sessionId = Guid.NewGuid();
                    var interval = new DateRange(
                        baseDate.AddDays(-item.DaysAgo).AddHours(item.Hour),
                        baseDate.AddDays(-item.DaysAgo).AddHours(item.Hour + 1));

                    dbContext.Sessions.Add(new Session(
                        sessionId,
                        item.Tutor.Id,
                        item.StudentId,
                        interval,
                        SessionStatus.Completed,
                        version: 2,
                        subject: item.Subject,
                        notes: "Sesiune finalizata.",
                        type: SessionType.Online,
                        meetingLink: $"https://meet.jit.si/TutorMatch-{sessionId:N}"));

                    dbContext.Ratings.Add(new Rating(sessionId, item.Tutor.Id, item.StudentId, item.Score, item.Review));
                }

                // 5. One completed UNRATED session for student@tutormatch.ro (ready to demo "Rate Tutor")
                var unratedSessionId = Guid.NewGuid();
                dbContext.Sessions.Add(new Session(
                    unratedSessionId,
                    tutors[2].Id,
                    student1Id,
                    new DateRange(baseDate.AddDays(-1).AddHours(14), baseDate.AddDays(-1).AddHours(15)),
                    SessionStatus.Completed,
                    version: 2,
                    subject: "Calculus & Linear Algebra",
                    notes: "Recapitulare pentru colocviu — pregatita pentru evaluare.",
                    type: SessionType.Online,
                    meetingLink: $"https://meet.jit.si/TutorMatch-{unratedSessionId:N}"));

                // 6. Two upcoming booked sessions for student@tutormatch.ro (1 Online + 1 Physical with GPS coordinates)
                var upcomingOnlineId = Guid.NewGuid();
                dbContext.Sessions.Add(new Session(
                    upcomingOnlineId,
                    tutors[0].Id,
                    student1Id,
                    new DateRange(baseDate.AddDays(3).AddHours(10), baseDate.AddDays(3).AddHours(11)),
                    SessionStatus.Booked,
                    version: 1,
                    subject: "Algorithms & Data Structures",
                    notes: "Pregatire arbori binari si programare dinamica.",
                    type: SessionType.Online,
                    meetingLink: $"https://meet.jit.si/TutorMatch-{upcomingOnlineId:N}"));

                var upcomingPhysicalId = Guid.NewGuid();
                dbContext.Sessions.Add(new Session(
                    upcomingPhysicalId,
                    tutors[1].Id,
                    student1Id,
                    new DateRange(baseDate.AddDays(3).AddHours(16), baseDate.AddDays(3).AddHours(17)),
                    SessionStatus.Booked,
                    version: 1,
                    subject: "C# & .NET",
                    notes: "Code review pe proiectul de facultate.",
                    type: SessionType.Physical,
                    locationName: "Biblioteca Centrala Universitara, Cluj-Napoca",
                    latitude: 46.7704,
                    longitude: 23.5892));

                dbContext.SaveChanges();
                transaction.Commit();
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        });
    }
}
