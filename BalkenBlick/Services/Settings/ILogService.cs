using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace BalkenBlick.Services.Settings
{
    public interface ILogService
    {
        Task LogAsync(string message);
    }
}
