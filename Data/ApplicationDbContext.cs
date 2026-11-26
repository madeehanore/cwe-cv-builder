using CWE.Models;
using Microsoft.EntityFrameworkCore;

namespace CWE.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Template> Templates => Set<Template>();
    public DbSet<CV> CVs => Set<CV>();
    public DbSet<PersonalDetails> PersonalDetails => Set<PersonalDetails>();
    public DbSet<Education> Educations => Set<Education>();
    public DbSet<WorkExperience> WorkExperiences => Set<WorkExperience>();
    public DbSet<VolunteerWork> VolunteerWorks => Set<VolunteerWork>();
    public DbSet<ExtracurricularActivity> ExtracurricularActivities => Set<ExtracurricularActivity>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<Certification> Certifications => Set<Certification>();
    public DbSet<Language> Languages => Set<Language>();
    public DbSet<Skill> Skills => Set<Skill>();
    public DbSet<Hobby> Hobbies => Set<Hobby>();
    public DbSet<ATSReport> ATSReports => Set<ATSReport>();
    public DbSet<Feedback> Feedbacks => Set<Feedback>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ---- Users ----
        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique();

        // ---- User -> CVs (one-to-many) ----
        modelBuilder.Entity<CV>()
            .HasOne(c => c.User)
            .WithMany(u => u.CVs)
            .HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // ---- Template -> CVs (one-to-many). Restrict: a template in use can't be deleted ----
        modelBuilder.Entity<CV>()
            .HasOne(c => c.Template)
            .WithMany(t => t.CVs)
            .HasForeignKey(c => c.TemplateId)
            .OnDelete(DeleteBehavior.Restrict);

        // ---- CV -> PersonalDetails (one-to-one) ----
        modelBuilder.Entity<PersonalDetails>()
            .HasOne(p => p.CV)
            .WithOne(c => c.PersonalDetails)
            .HasForeignKey<PersonalDetails>(p => p.CVId)
            .OnDelete(DeleteBehavior.Cascade);

        // ---- CV -> child collections (one-to-many, cascade delete) ----
        // Deleting a CV cleans up every section that belongs to it.
        modelBuilder.Entity<Education>()
            .HasOne(e => e.CV)
            .WithMany(c => c.EducationEntries)
            .HasForeignKey(e => e.CVId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<WorkExperience>()
            .HasOne(w => w.CV)
            .WithMany(c => c.WorkExperiences)
            .HasForeignKey(w => w.CVId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<VolunteerWork>()
            .HasOne(v => v.CV)
            .WithMany(c => c.VolunteerWorks)
            .HasForeignKey(v => v.CVId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ExtracurricularActivity>()
            .HasOne(a => a.CV)
            .WithMany(c => c.ExtracurricularActivities)
            .HasForeignKey(a => a.CVId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Project>()
            .HasOne(p => p.CV)
            .WithMany(c => c.Projects)
            .HasForeignKey(p => p.CVId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Certification>()
            .HasOne(c => c.CV)
            .WithMany(cv => cv.Certifications)
            .HasForeignKey(c => c.CVId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Language>()
            .HasOne(l => l.CV)
            .WithMany(c => c.Languages)
            .HasForeignKey(l => l.CVId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Skill>()
            .HasOne(s => s.CV)
            .WithMany(c => c.Skills)
            .HasForeignKey(s => s.CVId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Hobby>()
            .HasOne(h => h.CV)
            .WithMany(c => c.Hobbies)
            .HasForeignKey(h => h.CVId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ATSReport>()
            .HasOne(r => r.CV)
            .WithMany(c => c.ATSReports)
            .HasForeignKey(r => r.CVId)
            .OnDelete(DeleteBehavior.Cascade);

        // ---- User -> Feedback (one-to-many, cascade) ----
        modelBuilder.Entity<Feedback>()
            .HasOne(f => f.User)
            .WithMany(u => u.Feedbacks)
            .HasForeignKey(f => f.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // ---- Seed starter templates so the Template Selection page has data from day one ----
        modelBuilder.Entity<Template>().HasData(
            new Template { TemplateId = 1, TemplateName = "Clarity", LayoutKey = "clarity", Description = "Clean single-column layout, ideal for first CVs and ATS parsing." },
            new Template { TemplateId = 2, TemplateName = "Horizon", LayoutKey = "horizon", Description = "Two-column layout with a sidebar for skills and languages." },
            new Template { TemplateId = 3, TemplateName = "Foundation", LayoutKey = "foundation", Description = "Education-first layout, suited to students and fresh graduates." },
            new Template { TemplateId = 4, TemplateName = "Momentum", LayoutKey = "momentum", Description = "Bold full-width header band with a confident, modern feel." },
            new Template { TemplateId = 5, TemplateName = "Timeline", LayoutKey = "timeline", Description = "A visual timeline rail connects your experience and education." }
        );
    }
}
