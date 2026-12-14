using System.Linq.Expressions;

namespace ServiceDesk.Application.Common.Specifications;

public interface ISpecification<T>
{
    Expression<Func<T, bool>> Criteria { get; }
}
