using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.4 | Owner: Assessment Engine | Status: DONE
// What exists: QuestionBankService managing Course Topics and reusable
//              Question Bank items (MCQ, TrueFalse, Written; Difficulty),
//              with single-correct validation for objective items, soft delete,
//              and Admin/Teacher role & ownership scoping (BR-04, BR-07).
// Depends on:  T2.1 (entities, ICurrentUserService), T2.2 (Courses, Groups, Teachers)
// Used by:     QuestionsController (T2.4), QuizService (T2.4), T3.3 (AI Question Generator)
// ═══════════════════════════════════════════════════════════════════════════
public class QuestionBankService : IQuestionBankService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public QuestionBankService(ApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<ServiceResult<IReadOnlyList<TopicDto>>> GetTopicsAsync(int? courseId = null, CancellationToken ct = default)
    {
        if (!CanManageBank())
            return ServiceResult<IReadOnlyList<TopicDto>>.Forbidden();

        var query = _db.Topics.AsNoTracking().AsQueryable();

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            query = query.Where(t => t.Course.Groups.Any(g => g.TeacherId == tid));
        }

        if (courseId.HasValue)
            query = query.Where(t => t.CourseId == courseId.Value);

        var items = await query
            .OrderBy(t => t.Course.Name)
            .ThenBy(t => t.Name)
            .Select(t => new TopicDto(
                t.Id,
                t.CourseId,
                t.Course.Name,
                t.Name,
                t.Questions.Count(q => !q.IsDeleted)))
            .ToListAsync(ct);

        return ServiceResult<IReadOnlyList<TopicDto>>.Success(items);
    }

    public async Task<ServiceResult<int>> CreateTopicAsync(TopicFormDto dto, CancellationToken ct = default)
    {
        if (!CanManageBank())
            return ServiceResult<int>.Forbidden();

        var name = (dto.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
            return ServiceResult<int>.Validation("Topic name is required.");

        if (!await CanAccessCourseAsync(dto.CourseId, ct))
            return ServiceResult<int>.Forbidden("You do not teach a group in this course.");

        var exists = await _db.Topics.AsNoTracking()
            .AnyAsync(t => t.CourseId == dto.CourseId && t.Name == name, ct);
        if (exists)
            return ServiceResult<int>.Validation("A topic with this name already exists in the selected course.");

        var topic = new Topic
        {
            CourseId = dto.CourseId,
            Name = name
        };

        _db.Topics.Add(topic);
        await _db.SaveChangesAsync(ct);
        return ServiceResult<int>.Success(topic.Id);
    }

    public async Task<ServiceResult> UpdateTopicAsync(TopicFormDto dto, CancellationToken ct = default)
    {
        if (!CanManageBank())
            return ServiceResult.Forbidden();

        var topic = await _db.Topics.FirstOrDefaultAsync(t => t.Id == dto.Id, ct);
        if (topic == null)
            return ServiceResult.NotFound("Topic not found.");

        if (!await CanAccessCourseAsync(topic.CourseId, ct) || !await CanAccessCourseAsync(dto.CourseId, ct))
            return ServiceResult.Forbidden();

        var name = (dto.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
            return ServiceResult.Validation("Topic name is required.");

        var duplicate = await _db.Topics.AsNoTracking()
            .AnyAsync(t => t.Id != topic.Id && t.CourseId == dto.CourseId && t.Name == name, ct);
        if (duplicate)
            return ServiceResult.Validation("A topic with this name already exists in the selected course.");

        topic.CourseId = dto.CourseId;
        topic.Name = name;
        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> DeleteTopicAsync(int topicId, CancellationToken ct = default)
    {
        if (!CanManageBank())
            return ServiceResult.Forbidden();

        var topic = await _db.Topics.FirstOrDefaultAsync(t => t.Id == topicId, ct);
        if (topic == null)
            return ServiceResult.NotFound("Topic not found.");

        if (!await CanAccessCourseAsync(topic.CourseId, ct))
            return ServiceResult.Forbidden();

        if (await _db.Questions.AsNoTracking().AnyAsync(q => q.TopicId == topicId, ct))
            return ServiceResult.Validation("Cannot delete a topic that has associated questions.");

        _db.Topics.Remove(topic);
        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult<PagedResult<QuestionListItemDto>>> GetQuestionsPagedAsync(
        string? search,
        int? courseId,
        int? topicId,
        QuestionType? type,
        Difficulty? difficulty,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        if (!CanManageBank())
            return ServiceResult<PagedResult<QuestionListItemDto>>.Forbidden();

        var (page, size) = PagedResult<QuestionListItemDto>.Normalize(pageNumber, pageSize);

        var query = _db.Questions.AsNoTracking()
            .Where(q => !q.IsDeleted);

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            query = query.Where(q => q.CreatedByTeacherId == tid
                                  || q.Topic.Course.Groups.Any(g => g.TeacherId == tid));
        }

        if (courseId.HasValue)
            query = query.Where(q => q.Topic.CourseId == courseId.Value);

        if (topicId.HasValue)
            query = query.Where(q => q.TopicId == topicId.Value);

        if (type.HasValue)
            query = query.Where(q => q.Type == type.Value);

        if (difficulty.HasValue)
            query = query.Where(q => q.Difficulty == difficulty.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(q => q.Text.Contains(term) || q.Topic.Name.Contains(term));
        }

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(q => q.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(q => new QuestionListItemDto(
                q.Id,
                q.TopicId,
                q.Topic.Name,
                q.Topic.CourseId,
                q.Topic.Course.Name,
                q.Type,
                q.Difficulty,
                q.Text,
                q.Points,
                q.IsAiGenerated,
                q.CreatedByTeacherId,
                q.CreatedByTeacher.FullName,
                q.Options.Count))
            .ToListAsync(ct);

        return ServiceResult<PagedResult<QuestionListItemDto>>.Success(new PagedResult<QuestionListItemDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = totalCount
        });
    }

    public async Task<ServiceResult<QuestionDetailDto>> GetQuestionByIdAsync(int id, CancellationToken ct = default)
    {
        if (!CanManageBank())
            return ServiceResult<QuestionDetailDto>.Forbidden();

        var q = await _db.Questions.AsNoTracking()
            .Where(x => x.Id == id && !x.IsDeleted)
            .Select(x => new QuestionDetailDto
            {
                Id = x.Id,
                TopicId = x.TopicId,
                TopicName = x.Topic.Name,
                CourseId = x.Topic.CourseId,
                CourseName = x.Topic.Course.Name,
                Type = x.Type,
                Text = x.Text,
                Difficulty = x.Difficulty,
                Points = x.Points,
                CreatedByTeacherId = x.CreatedByTeacherId,
                IsAiGenerated = x.IsAiGenerated,
                Options = x.Options
                    .OrderBy(o => o.Order)
                    .Select(o => new QuestionOptionDto(o.Id, o.Text, o.IsCorrect, o.Order))
                    .ToList()
            })
            .FirstOrDefaultAsync(ct);

        if (q == null)
            return ServiceResult<QuestionDetailDto>.NotFound("Question not found.");

        if (!await CanEditQuestionEntityAsync(q.CreatedByTeacherId, q.CourseId, allowCoursePeerRead: true, ct))
            return ServiceResult<QuestionDetailDto>.Forbidden();

        return ServiceResult<QuestionDetailDto>.Success(q);
    }

    public async Task<ServiceResult<int>> CreateQuestionAsync(QuestionFormDto dto, CancellationToken ct = default)
    {
        if (!CanManageBank())
            return ServiceResult<int>.Forbidden();

        var topic = await _db.Topics.AsNoTracking().FirstOrDefaultAsync(t => t.Id == dto.TopicId, ct);
        if (topic == null)
            return ServiceResult<int>.Validation("Selected topic does not exist.");

        if (!await CanAccessCourseAsync(topic.CourseId, ct))
            return ServiceResult<int>.Forbidden("You are not assigned to this course.");

        var validation = ValidateQuestionForm(dto, out var normalizedOptions);
        if (validation != null)
            return ServiceResult<int>.Validation(validation);

        var ownerTeacherId = await ResolveOwnerTeacherIdAsync(topic.CourseId, ct);
        if (!ownerTeacherId.HasValue)
            return ServiceResult<int>.Validation("At least one teacher must exist to own question bank items.");

        var question = new Question
        {
            TopicId = dto.TopicId,
            Type = dto.Type,
            Text = dto.Text.Trim(),
            Difficulty = dto.Difficulty,
            Points = Math.Round(dto.Points, 2),
            CreatedByTeacherId = ownerTeacherId.Value,
            IsAiGenerated = dto.IsAiGenerated,
            IsDeleted = false,
            Options = normalizedOptions
        };

        _db.Questions.Add(question);
        await _db.SaveChangesAsync(ct);
        return ServiceResult<int>.Success(question.Id);
    }

    public async Task<ServiceResult> UpdateQuestionAsync(QuestionFormDto dto, CancellationToken ct = default)
    {
        if (!CanManageBank())
            return ServiceResult.Forbidden();

        var question = await _db.Questions
            .Include(q => q.Topic)
            .Include(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == dto.Id && !q.IsDeleted, ct);

        if (question == null)
            return ServiceResult.NotFound("Question not found.");

        if (!await CanEditQuestionEntityAsync(question.CreatedByTeacherId, question.Topic.CourseId, allowCoursePeerRead: false, ct))
            return ServiceResult.Forbidden();

        var newTopic = await _db.Topics.AsNoTracking().FirstOrDefaultAsync(t => t.Id == dto.TopicId, ct);
        if (newTopic == null)
            return ServiceResult.Validation("Selected topic does not exist.");

        if (!await CanAccessCourseAsync(newTopic.CourseId, ct))
            return ServiceResult.Forbidden();

        // Preserve historical attempt integrity if answers already exist for this question
        var hasAttemptAnswers = await _db.AttemptAnswers.AsNoTracking().AnyAsync(a => a.QuestionId == question.Id, ct);
        if (hasAttemptAnswers && question.Type != dto.Type)
            return ServiceResult.Validation("Cannot change question type after students have answered this question.");

        var validation = ValidateQuestionForm(dto, out var normalizedOptions);
        if (validation != null)
            return ServiceResult.Validation(validation);

        question.TopicId = dto.TopicId;
        question.Type = dto.Type;
        question.Text = dto.Text.Trim();
        question.Difficulty = dto.Difficulty;
        question.Points = Math.Round(dto.Points, 2);

        if (hasAttemptAnswers)
        {
            // Update options in-place when possible so SelectedOptionId FKs stay intact
            var existingById = question.Options.ToDictionary(o => o.Id);
            foreach (var incoming in normalizedOptions)
            {
                var matchingExisting = dto.Options
                    .Where(o => o.Id > 0 && existingById.ContainsKey(o.Id) && o.Text.Trim() == incoming.Text)
                    .Select(o => existingById[o.Id])
                    .FirstOrDefault();

                if (matchingExisting != null)
                {
                    matchingExisting.Text = incoming.Text;
                    matchingExisting.IsCorrect = incoming.IsCorrect;
                    matchingExisting.Order = incoming.Order;
                }
            }

            if (question.Options.Count != normalizedOptions.Count)
            {
                return ServiceResult.Validation("Cannot add or remove options after students have answered this question.");
            }
        }
        else
        {
            _db.QuestionOptions.RemoveRange(question.Options);
            foreach (var opt in normalizedOptions)
            {
                question.Options.Add(opt);
            }
        }

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> SoftDeleteQuestionAsync(int id, CancellationToken ct = default)
    {
        if (!CanManageBank())
            return ServiceResult.Forbidden();

        var question = await _db.Questions
            .Include(q => q.Topic)
            .FirstOrDefaultAsync(q => q.Id == id && !q.IsDeleted, ct);

        if (question == null)
            return ServiceResult.NotFound("Question not found.");

        if (!await CanEditQuestionEntityAsync(question.CreatedByTeacherId, question.Topic.CourseId, allowCoursePeerRead: false, ct))
            return ServiceResult.Forbidden();

        question.IsDeleted = true;
        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetCourseOptionsAsync(CancellationToken ct = default)
    {
        if (!CanManageBank()) return Array.Empty<LookupOptionDto>();

        var query = _db.Courses.AsNoTracking();
        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            query = query.Where(c => c.Groups.Any(g => g.TeacherId == tid));
        }

        return await query.OrderBy(c => c.Name)
            .Select(c => new LookupOptionDto(c.Id, c.Name))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetTopicOptionsAsync(int? courseId = null, CancellationToken ct = default)
    {
        if (!CanManageBank()) return Array.Empty<LookupOptionDto>();

        var query = _db.Topics.AsNoTracking();
        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            query = query.Where(t => t.Course.Groups.Any(g => g.TeacherId == tid));
        }

        if (courseId.HasValue)
            query = query.Where(t => t.CourseId == courseId.Value);

        return await query.OrderBy(t => t.Course.Name).ThenBy(t => t.Name)
            .Select(t => new LookupOptionDto(t.Id, $"{t.Course.Name} — {t.Name}"))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<QuestionListItemDto>> GetBankQuestionsForCourseAsync(int courseId, int? topicId = null, CancellationToken ct = default)
    {
        if (!CanManageBank()) return Array.Empty<QuestionListItemDto>();

        var query = _db.Questions.AsNoTracking()
            .Where(q => !q.IsDeleted && q.Topic.CourseId == courseId);

        if (topicId.HasValue)
            query = query.Where(q => q.TopicId == topicId.Value);

        return await query
            .OrderBy(q => q.Topic.Name)
            .ThenBy(q => q.Id)
            .Select(q => new QuestionListItemDto(
                q.Id,
                q.TopicId,
                q.Topic.Name,
                q.Topic.CourseId,
                q.Topic.Course.Name,
                q.Type,
                q.Difficulty,
                q.Text,
                q.Points,
                q.IsAiGenerated,
                q.CreatedByTeacherId,
                q.CreatedByTeacher.FullName,
                q.Options.Count))
            .ToListAsync(ct);
    }

    private static string? ValidateQuestionForm(QuestionFormDto dto, out List<QuestionOption> normalizedOptions)
    {
        normalizedOptions = new List<QuestionOption>();

        if (string.IsNullOrWhiteSpace(dto.Text))
            return "Question text is required.";

        if (dto.Points <= 0m)
            return "Question points must be greater than zero.";

        if (dto.Type == QuestionType.Written)
            return null;

        var cleanOptions = dto.Options
            .Where(o => !string.IsNullOrWhiteSpace(o.Text))
            .Select((o, idx) => new QuestionOption
            {
                Text = o.Text.Trim(),
                IsCorrect = o.IsCorrect,
                Order = o.Order > 0 ? o.Order : idx + 1
            })
            .OrderBy(o => o.Order)
            .ToList();

        if (dto.Type == QuestionType.TrueFalse && cleanOptions.Count == 0)
        {
            return "True/False questions require two options (True and False) with one marked correct.";
        }

        if (dto.Type == QuestionType.TrueFalse && cleanOptions.Count != 2)
            return "True/False questions must have exactly 2 options.";

        if (dto.Type == QuestionType.MCQ && cleanOptions.Count < 2)
            return "MCQ questions require at least 2 non-empty options.";

        if (cleanOptions.Count(o => o.IsCorrect) != 1)
            return "Objective questions (MCQ and True/False) must have exactly one correct option.";

        for (var i = 0; i < cleanOptions.Count; i++)
        {
            cleanOptions[i].Order = i + 1;
        }

        normalizedOptions = cleanOptions;
        return null;
    }

    private bool CanManageBank() =>
        _currentUser.IsAuthenticated
        && (_currentUser.IsInRole(nameof(RoleName.Admin)) || _currentUser.IsInRole(nameof(RoleName.Teacher)));

    private async Task<bool> CanAccessCourseAsync(int courseId, CancellationToken ct)
    {
        if (_currentUser.IsInRole(nameof(RoleName.Admin)))
            return await _db.Courses.AsNoTracking().AnyAsync(c => c.Id == courseId, ct);

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            return await _db.Groups.AsNoTracking().AnyAsync(g => g.CourseId == courseId && g.TeacherId == tid, ct);
        }

        return false;
    }

    private async Task<bool> CanEditQuestionEntityAsync(int createdByTeacherId, int courseId, bool allowCoursePeerRead, CancellationToken ct)
    {
        if (_currentUser.IsInRole(nameof(RoleName.Admin))) return true;
        if (!_currentUser.IsInRole(nameof(RoleName.Teacher)) || !_currentUser.TeacherId.HasValue) return false;

        var tid = _currentUser.TeacherId.Value;
        if (createdByTeacherId == tid) return true;

        return allowCoursePeerRead && await CanAccessCourseAsync(courseId, ct);
    }

    private async Task<int?> ResolveOwnerTeacherIdAsync(int courseId, CancellationToken ct)
    {
        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
            return _currentUser.TeacherId.Value;

        var courseTeacherId = await _db.Groups.AsNoTracking()
            .Where(g => g.CourseId == courseId)
            .Select(g => (int?)g.TeacherId)
            .FirstOrDefaultAsync(ct);

        if (courseTeacherId.HasValue) return courseTeacherId.Value;

        return await _db.Teachers.AsNoTracking()
            .Select(t => (int?)t.Id)
            .FirstOrDefaultAsync(ct);
    }
}
