using System.ComponentModel.DataAnnotations;

namespace Game1.Models;

// "Teach Mysykai": the student teaches the kitten; the kitten's knowledge is the platform's own model
// (Bayesian Knowledge Tracing per concept + an ML.NET classifier of explanations). See Services/MascotBrain.cs.

/// <summary>What the student's kitten knows about one concept (a topic of a course): P(know) of BKT.</summary>
public class KittenKnowledge
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int CourseId { get; set; }
    public CourseEntity Course { get; set; } = null!;
    /// <summary>Concept = the Topic of the course's questions (original language).</summary>
    [MaxLength(100)] public string Topic { get; set; } = "";
    public double PKnow { get; set; }
    public int Explanations { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>A typical wrong idea about a concept; the kitten starts a lesson by confessing one of them.</summary>
public class Misconception
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public CourseEntity Course { get; set; } = null!;
    [MaxLength(100)] public string Topic { get; set; } = "";
    /// <summary>The kitten's words, e.g. "I think WHERE and HAVING are the same thing".</summary>
    [MaxLength(500)] public string Text { get; set; } = "";
    /// <summary>kk | ru | en — the course language it is written in.</summary>
    [MaxLength(5)] public string Lang { get; set; } = "ru";
    /// <summary>teacher | ai | game (a best fake answer of "False answer", approved by the teacher).</summary>
    [MaxLength(20)] public string Source { get; set; } = "teacher";
    public int? CreatedById { get; set; }
    /// <summary>Lines from games wait for the teacher's approval; only approved lines are used by the kitten.</summary>
    public bool Approved { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>One "Teach Mysykai" run. Status: teaching → exam → done.</summary>
public class TeachSession
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int CourseId { get; set; }
    public CourseEntity Course { get; set; } = null!;
    /// <summary>Concepts taught in this run, "|"-separated (1–3).</summary>
    [MaxLength(400)] public string Topics { get; set; } = "";
    [MaxLength(5)] public string Lang { get; set; } = "ru";
    [MaxLength(20)] public string Status { get; set; } = "teaching";
    /// <summary>Kitten's exam: question ids and its answers, JSON (decided on the server from P(know)).</summary>
    public string? Exam { get; set; }
    public int ExamCorrect { get; set; }
    public int ExamTotal { get; set; }
    public int Stars { get; set; }
    public int Xp { get; set; }
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? FinishedAt { get; set; }
    public List<TeachTurn> Turns { get; set; } = [];
}

/// <summary>
/// One exchange: the kitten's line and (for student turns) the explanation with its label.
/// Label / TeacherLabel: correct | partial | wrong. Source of the predicted label: model | llm | rule.
/// Teacher labels are the training data of the classifier.
/// </summary>
public class TeachTurn
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    public TeachSession Session { get; set; } = null!;
    [MaxLength(100)] public string Topic { get; set; } = "";
    /// <summary>kitten | student</summary>
    [MaxLength(10)] public string Who { get; set; } = "kitten";
    [MaxLength(4000)] public string Text { get; set; } = "";
    [MaxLength(10)] public string? Label { get; set; }
    public double? Confidence { get; set; }
    [MaxLength(10)] public string? LabelSource { get; set; }
    [MaxLength(10)] public string? TeacherLabel { get; set; }
    public int? LabeledById { get; set; }
    public DateTime? LabeledAt { get; set; }
    public double? PKnowBefore { get; set; }
    public double? PKnowAfter { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
