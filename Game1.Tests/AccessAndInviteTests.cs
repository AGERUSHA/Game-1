using Game1.Models;
using Game1.Services;
using Microsoft.EntityFrameworkCore;

namespace Game1.Tests;

public class AccessAndInviteTests
{
    [Fact]
    public void Codes_use_an_unambiguous_alphabet_and_normalize()
    {
        for (var i = 0; i < 200; i++)
        {
            var c = InviteService.RandomCode();
            Assert.Equal(6, c.Length);
            Assert.DoesNotContain('0', c); Assert.DoesNotContain('O', c); Assert.DoesNotContain('1', c); Assert.DoesNotContain('I', c);
        }
        Assert.Equal("AB3C9D", InviteService.NormalizeCode(" ab3-c9d "));
        Assert.Equal("", InviteService.NormalizeCode(null));
    }

    [Fact]
    public void Link_problems_are_detected()
    {
        Assert.Null(InviteService.LinkProblem(new CourseInviteLink()));
        Assert.Equal("revoked", InviteService.LinkProblem(new CourseInviteLink { Revoked = true }));
        Assert.Equal("expired", InviteService.LinkProblem(new CourseInviteLink { ExpiresAt = DateTime.UtcNow.AddMinutes(-1) }));
        Assert.Equal("full", InviteService.LinkProblem(new CourseInviteLink { MaxUses = 2, Uses = 2 }));
    }

    [Fact]
    public async Task Teacher_sees_only_own_courses_and_own_section_students()
    {
        using var t = new TestDb();
        var owner = t.AddUser("owner@x.kz", "teacher");
        var helper = t.AddUser("helper@x.kz", "teacher");
        var stranger = t.AddUser("stranger@x.kz", "teacher");
        var s1 = t.AddUser("s1@x.kz"); var s2 = t.AddUser("s2@x.kz");
        var course = t.AddCourse(owner.Id);
        var sec = new CourseSection { CourseId = course.Id, Name = "A" };
        t.Db.CourseSections.Add(sec); t.Db.SaveChanges();
        t.Db.SectionTeachers.Add(new SectionTeacher { SectionId = sec.Id, UserId = helper.Id });
        t.Db.Enrollments.Add(new Enrollment { UserId = s1.Id, CourseId = course.Id, SectionId = sec.Id });
        t.Db.Enrollments.Add(new Enrollment { UserId = s2.Id, CourseId = course.Id });
        t.Db.SaveChanges();

        var ownerAccess = new AccessService(t.Db, TestDb.As(owner));
        var helperAccess = new AccessService(t.Db, TestDb.As(helper));
        var strangerAccess = new AccessService(t.Db, TestDb.As(stranger));

        Assert.Equal(2, await ownerAccess.TaughtEnrollments(owner.Id).CountAsync());
        Assert.Equal([s1.Id], await helperAccess.TaughtEnrollments(helper.Id).Select(e => e.UserId).ToListAsync());
        Assert.Empty(await strangerAccess.TaughtEnrollments(stranger.Id).ToListAsync());
        Assert.True(await helperAccess.TaughtCourses(helper.Id).AnyAsync(c => c.Id == course.Id));
        Assert.Null(await helperAccess.OwnedCourseAsync(course.Id));   // a section teacher can't manage the course
        Assert.NotNull(await ownerAccess.OwnedCourseAsync(course.Id));
        Assert.True(await helperAccess.CanSeeStudentAsync(helper.Id, s1.Id));
        Assert.False(await helperAccess.CanSeeStudentAsync(helper.Id, s2.Id));
    }

    [Fact]
    public async Task Dean_sees_only_students_of_own_faculty()
    {
        using var t = new TestDb();
        var dean = t.AddUser("dean@x.kz", "dean");
        var f1 = new Faculty { Name = "F1", DeanId = dean.Id }; var f2 = new Faculty { Name = "F2" };
        t.Db.Faculties.AddRange(f1, f2); t.Db.SaveChanges();
        var g1 = new StudyGroup { FacultyId = f1.Id, Name = "G1" }; var g2 = new StudyGroup { FacultyId = f2.Id, Name = "G2" };
        t.Db.StudyGroups.AddRange(g1, g2); t.Db.SaveChanges();
        var mine = t.AddUser("a@x.kz", groupId: g1.Id); var other = t.AddUser("b@x.kz", groupId: g2.Id);

        var access = new AccessService(t.Db, TestDb.As(dean));
        Assert.True(await access.CanSeeStudentAsync(dean.Id, mine.Id));
        Assert.False(await access.CanSeeStudentAsync(dean.Id, other.Id));
        Assert.True(await access.ManagesGroupAsync(dean.Id, g1.Id));
        Assert.False(await access.ManagesGroupAsync(dean.Id, g2.Id));
        Assert.Equal(["F1"], await access.DeanFaculties(dean.Id).Select(f => f.Name).ToListAsync());
    }

    [Fact]
    public async Task Rbac_matrix_takes_rights_away()
    {
        using var t = new TestDb();
        var teacher = t.AddUser("t@x.kz", "teacher");
        var access = new AccessService(t.Db, TestDb.As(teacher));
        var saved = PlatformSettings.Current.Permissions.ToDictionary();
        try
        {
            PlatformSettings.Current.Permissions.Remove("grade|teacher");
            Assert.True(await access.CanAsync("grade"));
            PlatformSettings.Current.Permissions["grade|teacher"] = "n";
            Assert.False(await access.CanAsync("grade"));
        }
        finally
        {
            PlatformSettings.Current.Permissions.Clear();
            foreach (var kv in saved) PlatformSettings.Current.Permissions[kv.Key] = kv.Value;
        }
    }

    [Fact]
    public async Task Join_by_link_enrols_and_counts_seats()
    {
        using var t = new TestDb();
        var teacher = t.AddUser("t@x.kz", "teacher");
        var s1 = t.AddUser("s1@x.kz"); var s2 = t.AddUser("s2@x.kz");
        var course = t.AddCourse(teacher.Id);
        var svc = new InviteService(t.Db, new Notifier(t.Db));
        var link = await svc.CreateLinkAsync(course.Id, null, 7, 1, false, teacher.Id);
        link = (await svc.FindLinkAsync(link.Code.ToLowerInvariant()))!;

        Assert.Equal("joined", (await svc.JoinByLinkAsync(s1, link)).Outcome);
        Assert.Equal("already", (await svc.JoinByLinkAsync(s1, link)).Outcome);
        Assert.Equal("full", (await svc.JoinByLinkAsync(s2, link)).Outcome);
        Assert.Equal("role", (await svc.JoinByLinkAsync(teacher, link)).Outcome);
        Assert.True(await t.Db.Enrollments.AnyAsync(e => e.UserId == s1.Id && e.CourseId == course.Id));
    }

    [Fact]
    public async Task Approval_link_creates_request_and_teacher_decides()
    {
        using var t = new TestDb();
        var teacher = t.AddUser("t@x.kz", "teacher");
        var s = t.AddUser("s@x.kz");
        var course = t.AddCourse(teacher.Id);
        var svc = new InviteService(t.Db, new Notifier(t.Db));
        var link = await svc.CreateLinkAsync(course.Id, null, 0, 0, true, teacher.Id);
        link = (await svc.FindLinkAsync(link.Code))!;
        Assert.Equal("pending", (await svc.JoinByLinkAsync(s, link)).Outcome);
        Assert.False(await t.Db.Enrollments.AnyAsync(e => e.UserId == s.Id));
        var req = await t.Db.CourseInvites.SingleAsync();
        Assert.Equal(1, await svc.DecideAsync(course.Id, [req.Id], approve: true));
        Assert.True(await t.Db.Enrollments.AnyAsync(e => e.UserId == s.Id && e.CourseId == course.Id));
        Assert.True(await t.Db.Notifications.AnyAsync(n => n.UserId == s.Id && n.Kind == "join_approved"));
    }

    [Fact]
    public async Task Personal_invitation_only_for_addressee_and_funnel_counts()
    {
        using var t = new TestDb();
        var teacher = t.AddUser("t@x.kz", "teacher");
        var invited = t.AddUser("me@x.kz");
        var other = t.AddUser("other@x.kz");
        var course = t.AddCourse(teacher.Id);
        var svc = new InviteService(t.Db, new Notifier(t.Db));
        var r = await svc.InviteEmailsAsync(course, null, ["me@x.kz", "new@x.kz", "t@x.kz"], "hi", teacher.Id, "ru", "http://x", "T");
        Assert.Equal(2, r.Created);   // the teacher's address is skipped
        Assert.Equal(1, r.Skipped);

        var inv = await svc.FindByTokenAsync((await t.Db.CourseInvites.FirstAsync(i => i.Email == "me@x.kz")).Token);
        Assert.False(await svc.RespondAsync(inv!, other, accept: true));
        Assert.True(await svc.RespondAsync(inv!, invited, accept: true));
        Assert.True(await t.Db.Enrollments.AnyAsync(e => e.UserId == invited.Id));

        var f = await svc.FunnelAsync(course.Id);
        Assert.Equal(2, f.Sent);
        Assert.Equal(1, f.Accepted);
    }

    [Fact]
    public async Task Reminders_at_most_once_a_day()
    {
        using var t = new TestDb();
        var teacher = t.AddUser("t@x.kz", "teacher");
        var course = t.AddCourse(teacher.Id);
        var svc = new InviteService(t.Db, new Notifier(t.Db));
        await svc.InviteEmailsAsync(course, null, ["a@x.kz"], null, teacher.Id, "ru", "http://x", "T");
        Assert.Equal(0, await svc.RemindAsync(course.Id, null));   // invited less than a day ago
        await t.Db.CourseInvites.ExecuteUpdateAsync(s => s.SetProperty(i => i.CreatedAt, DateTime.UtcNow.AddDays(-2)));
        Assert.Equal(1, await svc.RemindAsync(course.Id, null));
        Assert.Equal(0, await svc.RemindAsync(course.Id, null));   // already reminded today
    }
}
