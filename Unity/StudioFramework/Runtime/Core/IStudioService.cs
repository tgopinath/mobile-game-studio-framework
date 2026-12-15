using System.Threading;
using System.Threading.Tasks;

namespace Studio.Core
{
    /// <summary>
    /// A framework or game service with an explicit lifecycle. Services are registered against a
    /// contract interface in <see cref="ServiceRegistry"/>, started in dependency order and shut
    /// down in reverse order.
    /// </summary>
    public interface IStudioService
    {
        /// <summary>Called once, after every declared dependency has initialised.</summary>
        Task InitializeAsync(CancellationToken cancellationToken);

        /// <summary>Called once, in reverse start order. Must not throw for routine cleanup.</summary>
        Task ShutdownAsync();
    }
}
