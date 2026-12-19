using RTSEngine.Core.Entities;

namespace RTSEngine.Core.State;

public class ProjectileState
{
    private readonly List<Projectile> _projectiles = [];
    private int _nextProjectileId = 1;

    public IReadOnlyList<Projectile> All => _projectiles;

    internal int NextId() => _nextProjectileId++;

    internal void Add(Projectile projectile) => _projectiles.Add(projectile);

    internal void RemoveAt(int index) => _projectiles.RemoveAt(index);

    internal void Clear()
    {
        _projectiles.Clear();
        _nextProjectileId = 1;
    }
}
