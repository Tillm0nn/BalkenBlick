using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using BalkenBlick.Models;

namespace BalkenBlick.Services.Camera.Interfaces
{
    public interface IFrameModelPoolService
    {
        public Task InitializePoolAsync(int poolSize);
        public FrameModel RentFrameModel();
        public void ReturnFrameModel(FrameModel model);
    }
}
