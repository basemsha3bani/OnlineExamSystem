using Domain.DTOs;
using Microsoft.AspNetCore.Mvc;
using OnlineExamSystem.Application.Interface;
using System;


namespace OnlineExamSystem.Controllers
{
    public class StudySubjectsController : Controller
    {
        private readonly IStudySubjectsService _service;
        public StudySubjectsController(IStudySubjectsService service) { _service = service; }

        public IActionResult Index(int page = 1, int pageSize = 10)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 1;
            if (pageSize > 100) pageSize = 100;

            var items = _service.list(page, pageSize);
            var total = _service.count();

            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.TotalCount = total;
            ViewBag.TotalPages = (int)Math.Ceiling(total / (double)pageSize);

            return View(items);
        }
        public IActionResult Create() => View(new Models.StudySubject());

        [HttpPost, ValidateAntiForgeryToken]
        public IActionResult Create(Models.StudySubject m)
        {
            if (!ModelState.IsValid) return View(m);
            try
            {
                _service.Add(StudySubjectDTO.Define(SubjectName: m.SubjectName.Trim(),
                    NumberOfChapters: m.NumberOfChapters));
                return RedirectToAction(nameof(Index));
            }
            catch (Domain.Exceptions.DomainException ex)
            {
                ModelState.AddModelError("", ex.Message);
            }
            return View(m);
        }
        // Edit/Delete same as DifficultyLevels - copy paste
        public IActionResult Edit(int? id) { if (id == null) return NotFound(); var e = _service.GetById((int)id); if (e == null) return NotFound(); return View(e); }
        [HttpPost, ValidateAntiForgeryToken]
        public IActionResult Edit(int id, StudySubjectDTO m) { if (id != m.Id) return NotFound(); if (ModelState.IsValid) { try { _service.Edit(m); return RedirectToAction(nameof(Index)); } catch (Domain.Exceptions.DomainException ex) { ModelState.AddModelError("", ex.Message); } } return View(m); }
        public IActionResult Delete(int? id) { if (id == null) return NotFound(); var e = _service.GetById((int)id); if (e == null) return NotFound(); return View(e); }
        [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
        public IActionResult DeleteConfirmed(int id) { _service.Delete(id); return RedirectToAction(nameof(Index)); }
    }
}
