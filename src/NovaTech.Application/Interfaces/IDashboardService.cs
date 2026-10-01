using NovaTech.Application.DTOs;

namespace NovaTech.Application.Interfaces;

public interface IDashboardService
{
    Task<DashboardViewModel> ObtenerResumenAsync();
}
