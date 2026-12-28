using Domain.Exceptions;
using Domain.DTOs;
using Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace Domain.Aggregates
{
    public class StudySubjects : Domain.Abstractions.IAggregateRoot
    {
        public const int MaxSubjectNameLength = 450;

        public int Id { get; private set; }
        public int NumberOfChapters { get; private set; } = 1;

        public string SubjectName { get; private set; }

        private StudySubjects() { }
        public static StudySubjects Define(int Id = default, int NumberOfChapters = 1, string SubjectName = default)
        {
            var value = new StudySubjects();
            value.ChangeId(Id);
            value.ChangeNumberOfChapters(NumberOfChapters);
            value.ChangeSubjectName(SubjectName);
            return value;
        }
        public void ChangeId(int value) => Id = EntityRules.NonNegative(value, "Id");
        public void ChangeNumberOfChapters(int value) => NumberOfChapters = EntityRules.Positive(value, "NumberOfChapters");
        public void ChangeSubjectName(string value)
        {
            var subjectName = EntityRules.Required(value, "SubjectName");
            if (subjectName.Length > MaxSubjectNameLength)
            {
                throw new Domain.Exceptions.DomainException($"SubjectName cannot exceed {MaxSubjectNameLength} characters.");
            }
            SubjectName = subjectName;
        }
        public void ValidateChapter(int chapter)
        {
            if (chapter < 1 || chapter > NumberOfChapters) throw new InvalidChapterException(chapter, NumberOfChapters);
        }

        public static void CheckDefinition(StudySubjectDTO model, IEnumerable<int> usedChapters)
        {
            int RequiredNumberOfChapters = usedChapters.Count() == 0 ? 1 : usedChapters.Max();
            if(model.NumberOfChapters < RequiredNumberOfChapters)
            {
                throw new InvalidNumberOfChapterException(RequiredNumberOfChapters);
            }
            var subject = StudySubjects.Define(Id: model.Id, SubjectName: model.SubjectName, NumberOfChapters: model.NumberOfChapters);
           
        }

    }
}
