@echo off
echo ==================================================
echo Garuda MCP Server Verification
echo ==================================================
echo.
echo Attempting to connect to http://127.0.0.1:12345/sse ...
echo.
echo IF IT WORKS: You will see "event: endpoint" and it will hang/wait.
echo IF IT FAILS: You will see "Connection refused" or errors.
echo.
echo Press Ctrl+C to stop the test.
echo.
curl -v -N http://127.0.0.1:12345/sse
pause
