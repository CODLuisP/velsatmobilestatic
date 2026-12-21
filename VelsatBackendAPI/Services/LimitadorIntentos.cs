using System.Collections.Concurrent;

namespace VelsatBackendAPI.Services
{
    /// <summary>
    /// Limita los intentos fallidos de login: por defecto 5 en 15 minutos por DNI.
    /// Está en memoria, así que se reinicia con la aplicación y no se comparte entre contenedores.
    /// </summary>
    public class LimitadorIntentos
    {
        private readonly int _maxFallos;
        private readonly TimeSpan _ventana;
        private readonly Func<DateTime> _ahora;
        private readonly ConcurrentDictionary<string, Queue<DateTime>> _fallos = new();

        public LimitadorIntentos() : this(5, TimeSpan.FromMinutes(15), () => DateTime.UtcNow) { }

        public LimitadorIntentos(int maxFallos, TimeSpan ventana, Func<DateTime> ahora)
        {
            _maxFallos = maxFallos;
            _ventana = ventana;
            _ahora = ahora;
        }

        /// <summary>Si la clave está bloqueada, devuelve cuánto falta para poder reintentar; si no, null.</summary>
        public TimeSpan? TiempoDeBloqueo(string clave)
        {
            if (!_fallos.TryGetValue(clave, out var cola)) return null;

            lock (cola)
            {
                var ahora = _ahora();
                Depurar(cola, ahora);
                if (cola.Count < _maxFallos) return null;
                return cola.Peek() + _ventana - ahora;
            }
        }

        public void RegistrarFallo(string clave)
        {
            var cola = _fallos.GetOrAdd(clave, _ => new Queue<DateTime>());
            lock (cola)
            {
                var ahora = _ahora();
                Depurar(cola, ahora);
                cola.Enqueue(ahora);
            }

            if (_fallos.Count > 5000) LimpiarVencidos();
        }

        public void Reiniciar(string clave)
        {
            _fallos.TryRemove(clave, out _);
        }

        private void Depurar(Queue<DateTime> cola, DateTime ahora)
        {
            while (cola.Count > 0 && cola.Peek() + _ventana <= ahora) cola.Dequeue();
        }

        private void LimpiarVencidos()
        {
            var ahora = _ahora();
            foreach (var par in _fallos)
            {
                lock (par.Value)
                {
                    Depurar(par.Value, ahora);
                    if (par.Value.Count == 0) _fallos.TryRemove(par.Key, out _);
                }
            }
        }
    }
}
