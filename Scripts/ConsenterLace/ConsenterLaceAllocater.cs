using Nebula.Roles.Assignment;
using Virial.Events.Role;
using Virial.Assignable;
using Nebula.Game;

namespace Consenter;

/// <summary>
/// 同意レースモードで使用される割り当て器です。
/// </summary>
public class ConsenterLaceAllocator : IRoleAllocator
{
    public void Assign(List<byte> impostors, List<byte> others)
    {
        RoleTable table = new();

        foreach (var p in impostors.Concat(others))
        {
            table.SetRole(p, Consenter.MyRole);
        }

        GameOperatorManager.Instance?.Run(new PreFixAssignmentEvent(table));

        table.Determine();
    }
}