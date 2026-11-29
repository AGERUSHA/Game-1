using Game1.Models;
using Microsoft.EntityFrameworkCore;

namespace Game1.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<ExternalLogin> ExternalLogins => Set<ExternalLogin>();
    public DbSet<EmailCode> EmailCodes => Set<EmailCode>();

    // Course content and student progress.
    public DbSet<CourseEntity> Courses => Set<CourseEntity>();
    public DbSet<ModuleEntity> Modules => Set<ModuleEntity>();
    public DbSet<LessonEntity> Lessons => Set<LessonEntity>();
    public DbSet<MaterialEntity> Materials => Set<MaterialEntity>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<LessonCompletion> LessonCompletions => Set<LessonCompletion>();
    public DbSet<MaterialMark> MaterialMarks => Set<MaterialMark>();
    /// <summary>Content language chosen per user and course (see Services/CourseLang).</summary>
    public DbSet<CourseLanguage> CourseLanguages => Set<CourseLanguage>();

    // Tests and assignments.
    public DbSet<TestEntity> Tests => Set<TestEntity>();
    public DbSet<QuestionEntity> Questions => Set<QuestionEntity>();
    public DbSet<TestAttempt> TestAttempts => Set<TestAttempt>();
    public DbSet<AssignmentEntity> Assignments => Set<AssignmentEntity>();
    public DbSet<SubmissionEntity> Submissions => Set<SubmissionEntity>();
    public DbSet<SubmissionFile> SubmissionFiles => Set<SubmissionFile>();

    // Gamification, notifications, study tools.
    public DbSet<XpEventEntity> XpEvents => Set<XpEventEntity>();
    public DbSet<NotificationEntity> Notifications => Set<NotificationEntity>();
    public DbSet<UserAchievement> UserAchievements => Set<UserAchievement>();
    public DbSet<DeckEntity> Decks => Set<DeckEntity>();
    public DbSet<FlashcardEntity> Flashcards => Set<FlashcardEntity>();
    public DbSet<CardReview> CardReviews => Set<CardReview>();
    public DbSet<FocusSession> FocusSessions => Set<FocusSession>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<AiMessage> AiMessages => Set<AiMessage>();
    public DbSet<LeagueResult> LeagueResults => Set<LeagueResult>();

    // Game zone history (Models/GameEntities.cs)
    public DbSet<GameSession> GameSessions => Set<GameSession>();
    public DbSet<GameStat> GameStats => Set<GameStat>();
    public DbSet<GameWaitlist> GameWaitlist => Set<GameWaitlist>();

    // Admin: audit log and platform settings (Models/AdminEntities.cs)
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<PlatformSetting> PlatformSettings => Set<PlatformSetting>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>().HasIndex(u => u.Email).IsUnique();

        b.Entity<ExternalLogin>().HasIndex(l => new { l.Provider, l.ProviderKey }).IsUnique();
        b.Entity<ExternalLogin>().HasIndex(l => new { l.UserId, l.Provider }).IsUnique();
        b.Entity<ExternalLogin>().HasOne(l => l.User).WithMany().OnDelete(DeleteBehavior.Cascade);

        b.Entity<EmailCode>().HasIndex(c => new { c.UserId, c.Purpose }).IsUnique();
        b.Entity<EmailCode>().HasOne(c => c.User).WithMany().OnDelete(DeleteBehavior.Cascade);

        b.Entity<CourseEntity>().ToTable("Courses");
        b.Entity<CourseEntity>().HasOne(c => c.Teacher).WithMany().OnDelete(DeleteBehavior.SetNull);
        b.Entity<ModuleEntity>().ToTable("Modules");
        b.Entity<LessonEntity>().ToTable("Lessons");
        b.Entity<MaterialEntity>().ToTable("Materials");

        // Deleting a user removes their progress; deleting a course removes its content.
        // (SQL Server forbids two cascade paths to one table, so the course side of
        // progress rows uses NoAction and the app deletes them first — see DeleteCourseAsync.)
        b.Entity<Enrollment>().HasIndex(e => new { e.UserId, e.CourseId }).IsUnique();
        b.Entity<Enrollment>().HasOne(e => e.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<Enrollment>().HasOne(e => e.Course).WithMany().OnDelete(DeleteBehavior.NoAction);
        b.Entity<LessonCompletion>().HasIndex(c => new { c.UserId, c.LessonId }).IsUnique();
        b.Entity<LessonCompletion>().HasOne(c => c.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<LessonCompletion>().HasOne(c => c.Lesson).WithMany().OnDelete(DeleteBehavior.NoAction);
        b.Entity<CourseLanguage>().HasIndex(x => new { x.UserId, x.CourseId }).IsUnique();
        b.Entity<CourseLanguage>().HasOne(x => x.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<CourseLanguage>().HasOne(x => x.Course).WithMany().OnDelete(DeleteBehavior.NoAction);
        b.Entity<MaterialMark>().HasIndex(m => new { m.UserId, m.MaterialId }).IsUnique();
        b.Entity<MaterialMark>().HasOne(m => m.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<MaterialMark>().HasOne(m => m.Material).WithMany().OnDelete(DeleteBehavior.NoAction);

        b.Entity<TestEntity>().ToTable("Tests");
        b.Entity<QuestionEntity>().ToTable("Questions");
        b.Entity<TestAttempt>().HasOne(a => a.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<TestAttempt>().HasOne(a => a.Test).WithMany().OnDelete(DeleteBehavior.NoAction);
        b.Entity<TestAttempt>().HasIndex(a => new { a.UserId, a.TestId });
        b.Entity<AssignmentEntity>().ToTable("Assignments");
        b.Entity<SubmissionEntity>().ToTable("Submissions");
        b.Entity<SubmissionEntity>().HasOne(x => x.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<SubmissionEntity>().HasOne(x => x.Assignment).WithMany().OnDelete(DeleteBehavior.NoAction);
        b.Entity<SubmissionEntity>().HasIndex(x => new { x.AssignmentId, x.UserId }).IsUnique();

        b.Entity<XpEventEntity>().ToTable("XpEvents");
        b.Entity<XpEventEntity>().HasIndex(x => new { x.UserId, x.RefKey }).IsUnique();
        b.Entity<XpEventEntity>().HasIndex(x => x.CreatedAt);
        b.Entity<NotificationEntity>().ToTable("Notifications");
        b.Entity<NotificationEntity>().HasIndex(x => new { x.UserId, x.CreatedAt });
        b.Entity<UserAchievement>().HasIndex(x => new { x.UserId, x.Key }).IsUnique();
        b.Entity<DeckEntity>().ToTable("Decks");
        b.Entity<DeckEntity>().HasOne(d => d.Course).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<FlashcardEntity>().ToTable("Flashcards");
        b.Entity<CardReview>().HasIndex(x => new { x.UserId, x.CardId }).IsUnique();
        b.Entity<CardReview>().HasOne(x => x.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<CardReview>().HasOne(x => x.Card).WithMany().OnDelete(DeleteBehavior.NoAction);
        b.Entity<AiMessage>().HasIndex(x => new { x.UserId, x.CreatedAt });
        b.Entity<LeagueResult>().HasIndex(x => new { x.UserId, x.WeekStart }).IsUnique();

        b.Entity<GameSession>().HasOne(x => x.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<GameSession>().HasIndex(x => new { x.UserId, x.GameId });
        b.Entity<GameSession>().HasIndex(x => new { x.GameId, x.FinishedAt });
        b.Entity<GameStat>().HasOne(x => x.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<GameStat>().HasIndex(x => new { x.UserId, x.GameId }).IsUnique();
        b.Entity<LeagueResult>().HasIndex(x => x.WeekStart);

        b.Entity<GameWaitlist>().HasOne(x => x.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<GameWaitlist>().HasIndex(x => new { x.UserId, x.GameId }).IsUnique();

        b.Entity<AuditEvent>().HasIndex(x => x.CreatedAt);
        b.Entity<AuditEvent>().HasIndex(x => new { x.Kind, x.CreatedAt });
    }
}
