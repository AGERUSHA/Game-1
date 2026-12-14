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
    public DbSet<IslandStep> IslandSteps => Set<IslandStep>();

    // Digital world: Coins journal and cosmetic inventory (Models/WorldEntities.cs)
    public DbSet<CoinTx> CoinTxs => Set<CoinTx>();
    public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();
    public DbSet<Friendship> Friendships => Set<Friendship>();
    public DbSet<IslandLike> IslandLikes => Set<IslandLike>();

    // Admin: audit log and platform settings (Models/AdminEntities.cs)
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<PlatformSetting> PlatformSettings => Set<PlatformSetting>();

    // University structure, course sections and invitations (Models/UniversityEntities.cs)
    public DbSet<Faculty> Faculties => Set<Faculty>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<StudyGroup> StudyGroups => Set<StudyGroup>();
    public DbSet<Semester> Semesters => Set<Semester>();
    public DbSet<CourseSection> CourseSections => Set<CourseSection>();
    public DbSet<SectionTeacher> SectionTeachers => Set<SectionTeacher>();
    public DbSet<SectionGroup> SectionGroups => Set<SectionGroup>();
    public DbSet<SectionDeadline> SectionDeadlines => Set<SectionDeadline>();
    public DbSet<DeadlineExtension> DeadlineExtensions => Set<DeadlineExtension>();
    public DbSet<CourseInviteLink> CourseInviteLinks => Set<CourseInviteLink>();
    public DbSet<CourseInvite> CourseInvites => Set<CourseInvite>();

    // "Teach Mysykai" (Models/MascotEntities.cs)
    public DbSet<KittenKnowledge> KittenKnowledges => Set<KittenKnowledge>();
    public DbSet<Misconception> Misconceptions => Set<Misconception>();
    public DbSet<TeachSession> TeachSessions => Set<TeachSession>();
    public DbSet<TeachTurn> TeachTurns => Set<TeachTurn>();

    // Real-time party games and tournaments (Models/PartyEntities.cs, Models/TournamentEntities.cs)
    public DbSet<PartyMatch> PartyMatches => Set<PartyMatch>();
    public DbSet<PartyMistake> PartyMistakes => Set<PartyMistake>();
    public DbSet<PlayerRating> PlayerRatings => Set<PlayerRating>();
    public DbSet<PlayerReport> PlayerReports => Set<PlayerReport>();
    public DbSet<PlayerSanction> PlayerSanctions => Set<PlayerSanction>();
    public DbSet<Tournament> Tournaments => Set<Tournament>();
    public DbSet<TournamentEntry> TournamentEntries => Set<TournamentEntry>();
    public DbSet<TournamentMatch> TournamentMatches => Set<TournamentMatch>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<PartyMatch>().HasOne(m => m.Course).WithMany().OnDelete(DeleteBehavior.SetNull);
        b.Entity<PartyMatch>().HasIndex(m => new { m.CourseId, m.FinishedAt });
        b.Entity<PartyMistake>().HasOne(m => m.Match).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<PartyMistake>().HasIndex(m => new { m.CourseId, m.Topic });
        b.Entity<PlayerRating>().HasOne(r => r.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<PlayerRating>().HasIndex(r => new { r.UserId, r.Mode }).IsUnique();
        b.Entity<PlayerReport>().HasOne(r => r.Target).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<PlayerReport>().HasIndex(r => new { r.Status, r.CreatedAt });
        b.Entity<PlayerSanction>().HasOne(s => s.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<PlayerSanction>().HasIndex(s => new { s.UserId, s.Until });
        b.Entity<Tournament>().HasOne(t => t.Course).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<TournamentEntry>().HasOne(e => e.Tournament).WithMany(t => t.Entries).OnDelete(DeleteBehavior.Cascade);
        b.Entity<TournamentEntry>().HasOne(e => e.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<TournamentEntry>().HasIndex(e => new { e.TournamentId, e.UserId }).IsUnique();
        b.Entity<TournamentMatch>().HasOne(m => m.Tournament).WithMany(t => t.Matches).OnDelete(DeleteBehavior.Cascade);

        b.Entity<KittenKnowledge>().HasOne(k => k.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<KittenKnowledge>().HasOne(k => k.Course).WithMany().OnDelete(DeleteBehavior.NoAction);
        b.Entity<KittenKnowledge>().HasIndex(k => new { k.UserId, k.CourseId, k.Topic }).IsUnique();
        b.Entity<Misconception>().HasOne(m => m.Course).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<Misconception>().HasIndex(m => new { m.CourseId, m.Topic });
        b.Entity<TeachSession>().HasOne(s => s.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<TeachSession>().HasOne(s => s.Course).WithMany().OnDelete(DeleteBehavior.NoAction);
        b.Entity<TeachSession>().HasIndex(s => new { s.UserId, s.StartedAt });
        b.Entity<TeachTurn>().HasOne(t => t.Session).WithMany(s => s.Turns).OnDelete(DeleteBehavior.Cascade);
        b.Entity<TeachTurn>().HasIndex(t => new { t.TeacherLabel, t.Who });

        // Structure: deleting a user never deletes a faculty or group — the reference is cleared instead.
        b.Entity<Faculty>().HasOne(f => f.Dean).WithMany().OnDelete(DeleteBehavior.SetNull);
        b.Entity<Faculty>().HasIndex(f => f.Name).IsUnique();
        b.Entity<Department>().HasOne(d => d.Faculty).WithMany(f => f.Departments).OnDelete(DeleteBehavior.Cascade);
        b.Entity<StudyGroup>().HasOne(g => g.Faculty).WithMany(f => f.Groups).OnDelete(DeleteBehavior.Cascade);
        b.Entity<StudyGroup>().HasOne(g => g.Department).WithMany(d => d.Groups).OnDelete(DeleteBehavior.NoAction);
        b.Entity<StudyGroup>().HasOne(g => g.Curator).WithMany().OnDelete(DeleteBehavior.NoAction);
        b.Entity<StudyGroup>().HasOne(g => g.Leader).WithMany().OnDelete(DeleteBehavior.NoAction);
        b.Entity<StudyGroup>().HasIndex(g => g.Name).IsUnique();
        b.Entity<User>().HasOne(u => u.StudyGroup).WithMany().HasForeignKey(u => u.GroupId).OnDelete(DeleteBehavior.SetNull);

        b.Entity<CourseSection>().HasOne(s => s.Course).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<SectionTeacher>().HasOne(t => t.Section).WithMany(s => s.Teachers).OnDelete(DeleteBehavior.Cascade);
        b.Entity<SectionTeacher>().HasOne(t => t.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<SectionTeacher>().HasIndex(t => new { t.SectionId, t.UserId }).IsUnique();
        b.Entity<SectionGroup>().HasOne(g => g.Section).WithMany(s => s.Groups).OnDelete(DeleteBehavior.Cascade);
        b.Entity<SectionGroup>().HasOne(g => g.Group).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<SectionGroup>().HasIndex(g => new { g.SectionId, g.GroupId }).IsUnique();
        b.Entity<SectionDeadline>().HasOne(d => d.Section).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<SectionDeadline>().HasOne(d => d.Assignment).WithMany().OnDelete(DeleteBehavior.NoAction);
        b.Entity<SectionDeadline>().HasIndex(d => new { d.SectionId, d.AssignmentId }).IsUnique();
        b.Entity<DeadlineExtension>().HasOne(d => d.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<DeadlineExtension>().HasOne(d => d.Assignment).WithMany().OnDelete(DeleteBehavior.NoAction);
        b.Entity<DeadlineExtension>().HasIndex(d => new { d.AssignmentId, d.UserId }).IsUnique();
        b.Entity<Enrollment>().HasOne(e => e.Section).WithMany().OnDelete(DeleteBehavior.NoAction);

        b.Entity<CourseInviteLink>().HasOne(l => l.Course).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<CourseInviteLink>().HasOne(l => l.Section).WithMany().OnDelete(DeleteBehavior.NoAction);
        b.Entity<CourseInviteLink>().HasIndex(l => l.Code).IsUnique();
        b.Entity<CourseInvite>().HasOne(i => i.Course).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<CourseInvite>().HasOne(i => i.Section).WithMany().OnDelete(DeleteBehavior.NoAction);
        b.Entity<CourseInvite>().HasOne(i => i.User).WithMany().OnDelete(DeleteBehavior.NoAction);
        b.Entity<CourseInvite>().HasIndex(i => i.Token).IsUnique();
        b.Entity<CourseInvite>().HasIndex(i => new { i.CourseId, i.Email });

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
        b.Entity<IslandStep>().HasOne(x => x.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<IslandStep>().HasIndex(x => new { x.UserId, x.LocationId, x.Stage }).IsUnique();
        b.Entity<LeagueResult>().HasIndex(x => x.WeekStart);
        b.Entity<CoinTx>().HasOne(x => x.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<CoinTx>().HasIndex(x => new { x.UserId, x.RefKey }).IsUnique();
        b.Entity<CoinTx>().HasIndex(x => new { x.Kind, x.CreatedAt });
        b.Entity<InventoryItem>().HasOne(x => x.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.Entity<InventoryItem>().HasIndex(x => new { x.UserId, x.ItemKey }).IsUnique();
        // friends: one row per pair and direction; both ends cascade-free on the second key (SQL Server forbids two cascade paths)
        b.Entity<Friendship>().HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Friendship>().HasOne(x => x.Friend).WithMany().HasForeignKey(x => x.FriendId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Friendship>().HasIndex(x => new { x.UserId, x.FriendId }).IsUnique();
        b.Entity<Friendship>().HasIndex(x => new { x.FriendId, x.Status });
        b.Entity<IslandLike>().HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<IslandLike>().HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<IslandLike>().HasIndex(x => new { x.UserId, x.OwnerId }).IsUnique();


        b.Entity<AuditEvent>().HasIndex(x => x.CreatedAt);
        b.Entity<AuditEvent>().HasIndex(x => new { x.Kind, x.CreatedAt });
    }
}
