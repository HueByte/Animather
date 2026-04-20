using Animather.Application.Dto;

namespace Animather.Application.Services;

public interface IGameTickService
{
    GameTickResult ProcessTick();
}
