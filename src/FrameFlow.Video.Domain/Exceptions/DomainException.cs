using System.Diagnostics.CodeAnalysis;

namespace FrameFlow.Video.Domain.Exceptions
{
    [ExcludeFromCodeCoverage]
    public class DomainException : Exception
    {
        public DomainException(string message) : base(message) { }
    }
}
