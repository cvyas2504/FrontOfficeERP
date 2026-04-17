==============================================
FRONTOFFICE ERP - SECTION E UPDATE
Complete Installation Guide
==============================================

YOUR ERROR WAS CAUSED BY:
The previous update files may have had namespace issues or
were not properly integrated into your existing code.
This update provides CLEAN, SEPARATED files that won't
break your existing app.

==============================================
STEP-BY-STEP INSTALLATION (Do in order!)
==============================================

STEP 1: RUN SQL SCRIPT (Do this first!)
----------------------------------------
Open your database panel (runasp.net SQL page or SSMS)
Run the file: CompanyMasters_Seed.sql

This creates the CompanyMasters table and adds 7 sample companies.
If you get error "table already exists" - that's fine, skip it.


STEP 2: COPY CONTROLLER
------------------------
Copy file: Controllers/CompanyMasterController.cs
To folder: YourProject/Controllers/

Your namespace in the controller is: FrontOfficeERP.Controllers
If your project uses a DIFFERENT namespace, open the file and
change "namespace FrontOfficeERP.Controllers" to match yours.


STEP 3: ADD COMPANY MASTER PAGE
--------------------------------
Create folder: Views/CompanyMaster/ (if not exists)
Copy file: Views/CompanyMaster/Index.cshtml
To folder: YourProject/Views/CompanyMaster/Index.cshtml


STEP 4: ADD NAVIGATION LINK
----------------------------
Open: Views/Shared/_Layout.cshtml
Find your sidebar/menu area and add this link:

    <a class="nav-link" href="/CompanyMaster">
        <i class="bi bi-building"></i> Company Master
    </a>

NOTE: Use href="/CompanyMaster" instead of asp-controller
      to avoid routing issues.


STEP 5: CHECK BOOTSTRAP ICONS
------------------------------
Open: Views/Shared/_Layout.cshtml
Find the <head> section and make sure this CSS is loaded:

    <link rel="stylesheet" href="https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/font/bootstrap-icons.min.css">

If it's already there, skip this step.


STEP 6: UPDATE SECTION E IN CASH REPORT
-----------------------------------------
Open: Views/CashReport/DailyCashReport.cshtml

ACTION A: Find your existing Section E block.
  Search for: "Section E" or "Company Wise Outstanding"
  
ACTION B: REPLACE the old Section E HTML with the new HTML from
  Views/CashReport/SectionE_CompanyOutstanding.cshtml
  
  Look for the comment "START HTML" in that file.
  Copy only the HTML part (the <div class="card"> block).

ACTION C: ADD the JavaScript to your existing @section Scripts.
  In the same file (SectionE_CompanyOutstanding.cshtml), look for
  "START JS". Copy ALL the <script> content and paste it inside
  your DailyCashReport.cshtml's existing @section Scripts block.
  
  IMPORTANT: Do NOT create a second @section Scripts!
  Just paste the <script> tags inside your existing one.

ACTION D: Add initSectionE() call in your document.ready:
  Find: $(document).ready(function () {
  Add inside it: initSectionE();
  
  Like this:
  $(document).ready(function () {
      initSectionE();  // <-- ADD THIS LINE
      // ... your other existing code ...
  });


STEP 7: DEPLOY & TEST
-----------------------
1. First deploy ONLY the SQL script (Step 1)
2. Then deploy the controller (Step 2)
3. Test: http://frontofficeerp.runasp.net/CompanyMaster
   - You should see the Company Master page
   - Try adding a new company
4. If Step 3 works, deploy the view changes (Steps 3-6)
5. Test: http://frontofficeerp.runasp.net/CashReport/DailyCashReport
   - Section E should show a dropdown with companies
   - Click "Add Row" to add more rows
   - Click the red X to remove a row
   - Click "+ New" to add a new company inline


==============================================
IF YOU GET ERROR AFTER DEPLOYING:
==============================================

ERROR FIX 1 - Table doesn't exist:
  Run CompanyMasters_Seed.sql on your database

ERROR FIX 2 - Namespace mismatch:
  Open CompanyMasterController.cs
  Change "namespace FrontOfficeERP.Controllers" to your project namespace

ERROR FIX 3 - Page not found:
  Make sure the file is in Views/CompanyMaster/Index.cshtml
  Make sure the controller is in Controllers/CompanyMasterController.cs

ERROR FIX 4 - Bootstrap Icons missing:
  Add the Bootstrap Icons CSS link to _Layout.cshtml (Step 5)

ERROR FIX 5 - initSectionE is not defined:
  Make sure you added the <script> block to @section Scripts (Step 6C)
  Make sure you added initSectionE() call in document.ready (Step 6D)

EMERGENCY ROLLBACK:
  If your entire app breaks, just delete:
  - Controllers/CompanyMasterController.cs
  - Views/CompanyMaster/ folder
  - Revert DailyCashReport.cshtml to old version
  Your app will work again.

==============================================
FILES INCLUDED:
==============================================
1. Controllers/CompanyMasterController.cs    - API for Add/Edit/Delete/List
2. Views/CompanyMaster/Index.cshtml           - Company management page
3. Views/CashReport/SectionE_CompanyOutstanding.cshtml - New Section E code
4. CompanyMasters_Seed.sql                    - Database table + seed data
5. README.txt                                 - This file
