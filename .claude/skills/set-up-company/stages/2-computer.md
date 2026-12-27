# Stage 2: it works on this computer

This needs no server of the company. pbar6 brings small databases with made-up orders.

1. Run the tests, one quarter after the other. Each takes 2 to 5 minutes, so give the command 10 minutes of time:

   ```bash
   company/dotnet.cmd run --project tests/Pbar6.Tests -- --part 1/4
   ```

2. Ask the person to start the made-up databases in PowerShell, in this folder, and to leave them running:

   ```powershell
   .\pbar playground
   ```

3. Look at them:

   ```bash
   ./pbar.cmd orders-details try
   ```

4. Offer the pages. People see the idea at once. The person starts them in another PowerShell, and opens http://localhost:5170:

   ```powershell
   .\pbar ui
   ```

5. Now the person can practice. With Fox, they type `/pbar:reflow practice`.

| Problem | Reason |
| --- | --- |
| A test about Kafka, Oracle or logs fails after you chose another version of a package | This version does not fit. Try another one |
| Tests with killed processes fail only sometimes | The virus scanner holds the files. Run this part again alone, and tell the person |
| `pbar` is blocked | Programs may not start from the `TEMP` folder. Put an allowed folder in front of the command: `TEMP=C:/allowed ./pbar.cmd check` |
| The computer has no SQLite | It is not a Windows computer. The message says what is missing |
