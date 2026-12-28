using Domain.DTOs;
using System.Collections.Generic;

namespace OnlineExamSystem.Application.Interface.DataRepository
{
    public interface IStudySubjectsOperations
    {
        void Add(StudySubjectDTO model);
        void Edit(StudySubjectDTO model);
        void Delete(int id);
        StudySubjectDTO GetById(int id);
        List<StudySubjectDTO> list();
        List<StudySubjectDTO> list(int page, int pageSize);
        int count();
    }
}
