# C-02 — Cartera a fecha efectiva

Fecha de verificación: 2026-12-14. Se reconstruyen CxC y CxP usando ventas, facturas, pagos, notas y aplicaciones cuya contabilización efectiva pertenece al corte. Un asiento futuro impide recurrir a la fecha de registro. Para documentos antiguos sin asiento se usa la fecha registrada, sin anticipar movimientos futuros.

GRNI usa las recepciones contabilizadas hasta el corte y las facturas contabilizadas hasta ese mismo corte. Cuando un pedido antiguo tiene recepciones sin evidencia contable suficiente, el corte histórico se rechaza con una explicación; el saldo actual existente se conserva. Las rutas de exportación devuelven un error de validación en ese caso.

## Evidencia

- Regresión CxC antes: esperado 200, obtenido 0. Después: 200 antes de cobros, 40 tras aplicación parcial y 0 tras devolución. Incluye otra empresa y una venta registrada antes de su contabilización futura.
- Regresión CxP antes: esperado 0, obtenido 236 en un corte anterior a la recepción. Después: 0; emisión retroactiva no anticipa una factura registrada posteriormente. Pago futuro de 60 conserva saldo 100 en el corte anterior y 40 en el posterior.
- Suite MySQL completa: 70 aprobadas, 0 fallidas, 1 omitida (certificado PFX opcional no suministrado a la suite). Resultado: `tests/OJunnySyS.Infrastructure.IntegrationTests/TestResults/c02-integration.trx`.
- Tras ampliar la misma prueba con recepción antigua sin asiento: 1 aprobada, 0 fallidas, 0 omitidas. Comprueba saldo actual conservado y rechazo explícito del histórico incompleto. Resultado: `c02-legacy.trx`. La suite completa anterior no incluía esta última ampliación.
- Playwright: C-01 y C-02 aprobados, 2/2. C-02 verifica la factura concreta por API y pantalla, exclusión antes de emitir, cobro parcial de 60 y saldo de 40.
- Capturas inspeccionadas: `artifacts/closure/c02/receivables-desktop.png` (1366×768) y `receivables-mobile.png` (390×844). Sin desborde horizontal del documento; la tabla conserva desplazamiento interno. La revisión visual global de las demás rutas sigue pendiente.
- Publicación de compilación QA y servidor aislados en puerto 5313, esquema ficticio `OJunnySyS_ClosureC02_Test`. No se despliega al servidor canónico ni se modifica información del usuario.

Los saldos desconocidos de sistemas antiguos no se reconstruyen por suposición. Esta corrección no cierra C-06 (semántica completa de fechas/períodos), C-12 (conciliación global) ni las demás fases del mandato.
