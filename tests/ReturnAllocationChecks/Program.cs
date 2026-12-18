using System;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Sales;

var first = ReturnAllocation.Cumulative(1.25m, 0.8125m, 187.51m, 33.75m);
var full = ReturnAllocation.Cumulative(1.25m, 1.25m, 187.51m, 33.75m);
if (first != (121.88m, 21.94m) || (full.Subtotal - first.Subtotal, full.Tax - first.Tax) != (65.63m, 11.81m))
    throw new Exception("Las devoluciones parciales no concilian.");
if (ReturnAllocation.Cumulative(2, 1, 1.01m, 0.19m) != (0.51m, 0.10m))
    throw new Exception("Regresión de redondeo en unidades enteras.");
foreach (var invalid in new[] { -0.1m, 0.12345m, 1.2501m })
{
    try { ReturnAllocation.Cumulative(1.25m, invalid, 187.51m, 33.75m); }
    catch (DomainException) { continue; }
    throw new Exception("Cantidad inválida aceptada.");
}
Console.WriteLine("OK: parcial, saldo, enteros, negativo, escala y exceso.");
