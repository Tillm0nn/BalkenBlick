using System;
using System.Collections.Generic;
using System.Text;
using BalkenBlick.Models;
using System.Collections.Concurrent;
using System.Threading.Tasks;

namespace BalkenBlick.Services.Camera
{
    public interface IFrameModelPoolService
    {
        public Task InitializePoolAsync(int poolSize);
        public FrameModel RentFrameModel();
        public void ReturnFrameModel(FrameModel model);
    }
    public class FrameModelPoolService : IFrameModelPoolService
    {
        private readonly ConcurrentBag<FrameModel> frameModelPool = new();

        /// <summary>
        /// Initialisiert den Frame-Modell-Pool mit einer bestimmten Größe.
        /// </summary>
        /// <param name="poolSize">Die Größe des Pools.</param>
        public async Task InitializePoolAsync(int poolSize)
        {
            for (int i = 0; i < poolSize; i++)
            {
                var model = new FrameModel();
                frameModelPool.Add(model);
            }
        }

        /// <summary>
        /// Entnimmt ein FrameModel aus dem Pool. Wenn der Pool leer ist, wird ein neues FrameModel erstellt. 
        /// </summary>
        /// <returns>Das entnommene FrameModel.</returns>
        public FrameModel RentFrameModel()
        {
            if (!frameModelPool.TryTake(out var model))
            {
                model = new FrameModel();
            }
            model.AddRef();
            return model;
        }

        /// <summary>
        /// Verringert den Referenzzähler des FrameModels und gibt es zurück in den Pool, wenn niemand mehr darauf verweist. 
        /// </summary>
        /// <param name="model">Das FrameModel, das zurückgegeben werden soll.</param>
        public void ReturnFrameModel(FrameModel model)
        {
            model.Release();
            if (model.refCount == 0)
            {
                model.Reset();
                frameModelPool.Add(model);
            }
        }
    }
}
