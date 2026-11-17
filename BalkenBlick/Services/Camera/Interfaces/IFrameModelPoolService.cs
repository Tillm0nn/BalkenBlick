using System;
using System.Collections.Generic;
using System.Text;
using BalkenBlick.Models;

namespace BalkenBlick.Services.Camera.Interfaces
{
    public interface IFrameModelPoolService
    {
        public void InitializePool(int poolSize);
        public FrameModel RentFrameModel();
        public void ReturnFrameModel(FrameModel model);
    }
}
