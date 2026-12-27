# Prueba integrada 5347
Usar exclusivamente una copia local desechable de QA sintética con las 116 migraciones hasta InterviewAgenda, seis candidaturas, dos empresas de prueba, el SKU THERM-949494 y sin almacén C11QA. El esquema OJunnySyS_Integrated5347 de 127.0.0.1:3329 debe ser nuevo para cada recorrido. No reutilizar la base ya probada.
1. Cargar fixture.sql con mysql en modo batch sin --force. Contiene un producto a cero y dos órdenes parciales de prueba.
2. Compilar Release, iniciar en http://127.0.0.1:5347 con migraciones de inicio y comprobar que se aplicaron FractionalTransfers y FractionalReceipts. No degradar a enteros.
3. Configurar REPORT_PROOF a una carpeta local de pruebas existente y las variables QA_PASSWORD_E2E_ADMIN, QA_PASSWORD_MANAGER, QA_PASSWORD_CASHIER y QA_PASSWORD_SEGUNDA para sus cuentas sintéticas. Ejecutar playwright test -c tests/IntegratedQA/playwright.config.js --workers=1 desde la raíz. Mantener el orden de los casos de inventario.
4. Tras completar, ejecutar verify.sql por entrada estándar en otra conexión al mismo esquema. Debe indicar 8 comprobaciones y conciliar los movimientos. El informe histórico de movimientos muestra el saldo de cada almacén.
5. Ejecutar dotnet run --project tests/ReturnAllocationChecks -c Release para validar la distribución de importes independientemente de la interfaz del POS.
