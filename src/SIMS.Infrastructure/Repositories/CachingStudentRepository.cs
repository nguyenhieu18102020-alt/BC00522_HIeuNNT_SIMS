using System.Collections.Concurrent;
using SIMS.Domain.Entities;
using SIMS.Domain.Interfaces;

namespace SIMS.Infrastructure.Repositories;

/// <summary>Decorator: adds caching without editing CsvStudentRepository (OCP, LSP).</summary>
public class CachingStudentRepository : IStudentRepository
{
    private readonly IStudentRepository _inner;
    private readonly ConcurrentDictionary<string, Student> _cache = new(StringComparer.OrdinalIgnoreCase);

    public CachingStudentRepository(IStudentRepository inner) => _inner = inner;

    public Student? GetById(string studentId)
    {
        if (_cache.TryGetValue(studentId, out var cached)) return cached;
        var student = _inner.GetById(studentId);
        if (student is not null) _cache[studentId] = student;
        return student;
    }

    public void Add(Student student)
    {
        _inner.Add(student);
        _cache.TryRemove(student.StudentId, out _);
    }

    public void AddRange(IReadOnlyCollection<Student> students)
    {
        _inner.AddRange(students);
        foreach (var s in students) _cache.TryRemove(s.StudentId, out _);
    }

    public void Update(Student student)
    {
        _inner.Update(student);
        _cache.TryRemove(student.StudentId, out _);           // a write invalidates the cached copy
    }

    public void Delete(string studentId)
    {
        _inner.Delete(studentId);
        _cache.TryRemove(studentId.Trim(), out _);
    }

    public IEnumerable<Student> GetAll() => _inner.GetAll();

    public int Count() => _inner.Count();
}
