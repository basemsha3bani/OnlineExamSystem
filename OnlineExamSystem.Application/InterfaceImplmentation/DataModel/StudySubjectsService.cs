using Domain.Entities;
using Domain.Aggregates;
using Domain.DTOs;
using OnlineExamSystem.Application.Interface.DataRepository;
using OnlineExamSystem.Application.Interface;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Caching.Distributed;
using System.Text.Json;
using System.Threading.Tasks;
using System;
namespace OnlineExamSystem.Application
{
    public class StudySubjectsService : IStudySubjectsService
    {
        private readonly IStudySubjectsOperations _ops;
        private readonly IQuestionsOperations questions;
        private readonly IExamOprations exams;
        private readonly IExamSectionsOperations sections;
        private readonly IDistributedCache _cache;
        private const string VersionKey = "subjects:v1:version";
        private static readonly DistributedCacheEntryOptions CacheOpts =
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30) };

        public StudySubjectsService(IStudySubjectsOperations ops, IQuestionsOperations questions, IExamOprations exams, IExamSectionsOperations sections, IDistributedCache cache)
        {
            _ops = ops; this.questions = questions; this.exams = exams; this.sections = sections; _cache = cache;
        }
        
        public void Add(StudySubjectDTO m) { Validate(m); _ops.Add(m); InvalidateAsync().GetAwaiter().GetResult(); }
        private static void Validate(StudySubjectDTO m) => Domain.Aggregates.StudySubjects.CheckDefinition(m, System.Array.Empty<int>());
        public void Delete(int id) { _ops.Delete(id); InvalidateAsync().GetAwaiter().GetResult(); }
        public void Edit(StudySubjectDTO m)
        {

            var used = questions.list().Where(q => q.StudySubjectId == m.Id)
                .Select(q => q.ChapterNumber)
                .Concat(
                        exams.list()
                              .Where(e => e.StudySubjectId == m.Id)
                             .SelectMany(e => sections.List(e.Id))
                              .SelectMany(s => s.ChapterNumbers)
                        ).GroupBy(g =>(int) g).Select(s=>s.First()).ToList();

            Domain.Aggregates.StudySubjects.CheckDefinition(m, used);
            _ops.Edit(m);
            InvalidateAsync().GetAwaiter().GetResult();
        }
        public StudySubjectDTO GetById(int id) => _ops.GetById(id);
        public List<StudySubjectDTO> list() => _ops.list();
        public List<StudySubjectDTO> list(int page, int pageSize)
        {
            var version = GetVersionAsync().GetAwaiter().GetResult();
            var key = $"subjects:v1:{version}:page:{page}:size:{pageSize}";

            var cached = _cache.GetString(key);
            if (cached != null)
                return JsonSerializer.Deserialize<List<StudySubjectDTO>>(cached);

            // miss: SQL + populate
            var fresh = _ops.list(page, pageSize);
            _cache.SetString(key, JsonSerializer.Serialize(fresh), CacheOpts);
            return fresh;
        }
        public int count() => _ops.count();
        private async Task<string> GetVersionAsync()
        {
            var v = await _cache.GetStringAsync(VersionKey);
            if (v == null)
            {
                v = "1";
                await _cache.SetStringAsync(VersionKey, v, new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1) });
            }
            return v;
        }
        private Task InvalidateAsync() => _cache.SetStringAsync(VersionKey, Guid.NewGuid().ToString("N"), new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1) });
    }
}
