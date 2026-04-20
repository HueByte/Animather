using Animather.Application.Dto;
using Animather.Domain.Entities;

namespace Animather.Application.Services;

public interface IPlayerService
{
    Result<Player> Register(string name);
}
