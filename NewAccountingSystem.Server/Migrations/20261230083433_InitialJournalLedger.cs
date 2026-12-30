using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NewAccountingSystem.Server.Migrations;

/// <inheritdoc />
public partial class _20261230083433_InitialJournalLedger : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AccountTypes",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AccountTypes", x => x.ID);
            });

        migrationBuilder.CreateTable(
            name: "JournalEntryTransactionTypes",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false),
                TypeName = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_JournalEntryTransactionTypes", x => x.ID);
            });

        migrationBuilder.CreateTable(
            name: "Permissions",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: true),
                PermissionCategory = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Permissions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Settings",
            columns: table => new
            {
                Key = table.Column<string>(type: "TEXT", nullable: false),
                Value = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Settings", x => x.Key);
            });

        migrationBuilder.CreateTable(
            name: "StockTransactionTypes",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StockTransactionTypes", x => x.ID);
            });

        migrationBuilder.CreateTable(
            name: "Users",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", nullable: false),
                UserName = table.Column<string>(type: "TEXT", nullable: true),
                FirstName = table.Column<string>(type: "TEXT", nullable: false),
                LastName = table.Column<string>(type: "TEXT", nullable: false),
                ProfilePhoto = table.Column<string>(type: "TEXT", nullable: false),
                RecoveryCode = table.Column<string>(type: "TEXT", nullable: false),
                Email = table.Column<string>(type: "TEXT", nullable: true),
                PasswordHash = table.Column<string>(type: "TEXT", nullable: true),
                PhoneNumber = table.Column<string>(type: "TEXT", nullable: true),
                UserType = table.Column<int>(type: "INTEGER", nullable: false),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Users", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Accounts",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Code = table.Column<string>(type: "TEXT", nullable: false),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                AccountTypeID = table.Column<int>(type: "INTEGER", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Accounts", x => x.ID);
                table.ForeignKey(
                    name: "FK_Accounts_AccountTypes_AccountTypeID",
                    column: x => x.AccountTypeID,
                    principalTable: "AccountTypes",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Accounts_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Categories",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Description = table.Column<string>(type: "TEXT", nullable: false),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Categories", x => x.ID);
                table.ForeignKey(
                    name: "FK_Categories_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CompanyInformations",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Address = table.Column<string>(type: "TEXT", nullable: false),
                FirstPhone = table.Column<string>(type: "TEXT", nullable: false),
                SecondPhone = table.Column<string>(type: "TEXT", nullable: false),
                Email = table.Column<string>(type: "TEXT", nullable: false),
                Logo = table.Column<string>(type: "TEXT", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CompanyInformations", x => x.ID);
                table.ForeignKey(
                    name: "FK_CompanyInformations_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Currencies",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                CurrencyName = table.Column<string>(type: "TEXT", nullable: false),
                CurrencySymbole = table.Column<string>(type: "TEXT", nullable: false),
                IsMainCurrency = table.Column<bool>(type: "INTEGER", nullable: false),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Currencies", x => x.ID);
                table.ForeignKey(
                    name: "FK_Currencies_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Messages",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                ToUser = table.Column<string>(type: "TEXT", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Messages", x => x.ID);
                table.ForeignKey(
                    name: "FK_Messages_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Messages_Users_ToUser",
                    column: x => x.ToUser,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Units",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Description = table.Column<string>(type: "TEXT", nullable: false),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Units", x => x.ID);
                table.ForeignKey(
                    name: "FK_Units_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserHistories",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                ModelName = table.Column<string>(type: "TEXT", nullable: false),
                Details = table.Column<string>(type: "TEXT", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserHistories", x => x.ID);
                table.ForeignKey(
                    name: "FK_UserHistories_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserPermissions",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                PermissionId = table.Column<string>(type: "TEXT", nullable: true),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserPermissions", x => x.ID);
                table.ForeignKey(
                    name: "FK_UserPermissions_Permissions_PermissionId",
                    column: x => x.PermissionId,
                    principalTable: "Permissions",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_UserPermissions_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "WareHouses",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Description = table.Column<string>(type: "TEXT", nullable: false),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WareHouses", x => x.ID);
                table.ForeignKey(
                    name: "FK_WareHouses_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AccountContacts",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                FirstPhone = table.Column<string>(type: "TEXT", nullable: false),
                SecondPhone = table.Column<string>(type: "TEXT", nullable: false),
                Email = table.Column<string>(type: "TEXT", nullable: false),
                Address = table.Column<string>(type: "TEXT", nullable: false),
                NIC = table.Column<string>(type: "TEXT", nullable: false),
                AccountID = table.Column<int>(type: "INTEGER", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AccountContacts", x => x.ID);
                table.ForeignKey(
                    name: "FK_AccountContacts_Accounts_AccountID",
                    column: x => x.AccountID,
                    principalTable: "Accounts",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AccountContacts_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Salery",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                EmployeeID = table.Column<int>(type: "INTEGER", nullable: false),
                TreasureAccountID = table.Column<int>(type: "INTEGER", nullable: true),
                Month = table.Column<int>(type: "INTEGER", nullable: false),
                Remarks = table.Column<string>(type: "TEXT", nullable: false),
                GivenAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Salery", x => x.ID);
                table.ForeignKey(
                    name: "FK_Salery_Accounts_EmployeeID",
                    column: x => x.EmployeeID,
                    principalTable: "Accounts",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Salery_Accounts_TreasureAccountID",
                    column: x => x.TreasureAccountID,
                    principalTable: "Accounts",
                    principalColumn: "ID");
                table.ForeignKey(
                    name: "FK_Salery_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AccountBalances",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Balance = table.Column<decimal>(type: "TEXT", nullable: false),
                CurrencyID = table.Column<int>(type: "INTEGER", nullable: false),
                AccountID = table.Column<int>(type: "INTEGER", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AccountBalances", x => x.ID);
                table.ForeignKey(
                    name: "FK_AccountBalances_Accounts_AccountID",
                    column: x => x.AccountID,
                    principalTable: "Accounts",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AccountBalances_Currencies_CurrencyID",
                    column: x => x.CurrencyID,
                    principalTable: "Currencies",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AccountBalances_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CurrencyExchanges",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                MainCurrencyID = table.Column<int>(type: "INTEGER", nullable: false),
                SubCurrencyID = table.Column<int>(type: "INTEGER", nullable: false),
                MainCurrencyAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                SubCurrencyAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                CurrencyExchangeRate = table.Column<decimal>(type: "TEXT", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CurrencyExchanges", x => x.ID);
                table.ForeignKey(
                    name: "FK_CurrencyExchanges_Currencies_MainCurrencyID",
                    column: x => x.MainCurrencyID,
                    principalTable: "Currencies",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_CurrencyExchanges_Currencies_SubCurrencyID",
                    column: x => x.SubCurrencyID,
                    principalTable: "Currencies",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_CurrencyExchanges_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "JournalEntries",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Debit = table.Column<decimal>(type: "TEXT", nullable: false),
                Credit = table.Column<decimal>(type: "TEXT", nullable: false),
                Balance = table.Column<decimal>(type: "TEXT", nullable: false),
                ChequePhoto = table.Column<string>(type: "TEXT", nullable: false),
                Remarks = table.Column<string>(type: "TEXT", nullable: false),
                CurrencyID = table.Column<int>(type: "INTEGER", nullable: false),
                TransactionTypeID = table.Column<int>(type: "INTEGER", nullable: false),
                AccountID = table.Column<int>(type: "INTEGER", nullable: false),
                ReferencedAccountId = table.Column<int>(type: "INTEGER", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_JournalEntries", x => x.ID);
                table.ForeignKey(
                    name: "FK_JournalEntries_Accounts_AccountID",
                    column: x => x.AccountID,
                    principalTable: "Accounts",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_JournalEntries_Accounts_ReferencedAccountId",
                    column: x => x.ReferencedAccountId,
                    principalTable: "Accounts",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_JournalEntries_Currencies_CurrencyID",
                    column: x => x.CurrencyID,
                    principalTable: "Currencies",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_JournalEntries_JournalEntryTransactionTypes_TransactionTypeID",
                    column: x => x.TransactionTypeID,
                    principalTable: "JournalEntryTransactionTypes",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_JournalEntries_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Purchases",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                AccountID = table.Column<int>(type: "INTEGER", nullable: false),
                PurchaseNo = table.Column<int>(type: "INTEGER", nullable: false),
                CurrencyID = table.Column<int>(type: "INTEGER", nullable: false),
                Remarks = table.Column<string>(type: "TEXT", nullable: false),
                TotalAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                ReceivedAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                RemainingAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                IsRefunded = table.Column<bool>(type: "INTEGER", nullable: false),
                IsHolded = table.Column<bool>(type: "INTEGER", nullable: false),
                CanAffectStock = table.Column<bool>(type: "INTEGER", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Purchases", x => x.ID);
                table.ForeignKey(
                    name: "FK_Purchases_Accounts_AccountID",
                    column: x => x.AccountID,
                    principalTable: "Accounts",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Purchases_Currencies_CurrencyID",
                    column: x => x.CurrencyID,
                    principalTable: "Currencies",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Purchases_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Sales",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                AccountID = table.Column<int>(type: "INTEGER", nullable: false),
                SaleNo = table.Column<int>(type: "INTEGER", nullable: false),
                CurrencyID = table.Column<int>(type: "INTEGER", nullable: false),
                Remarks = table.Column<string>(type: "TEXT", nullable: false),
                TotalAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                ReceivedAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                RemainingAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                IsRefunded = table.Column<bool>(type: "INTEGER", nullable: false),
                IsHolded = table.Column<bool>(type: "INTEGER", nullable: false),
                CanAffectStock = table.Column<bool>(type: "INTEGER", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Sales", x => x.ID);
                table.ForeignKey(
                    name: "FK_Sales_Accounts_AccountID",
                    column: x => x.AccountID,
                    principalTable: "Accounts",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Sales_Currencies_CurrencyID",
                    column: x => x.CurrencyID,
                    principalTable: "Currencies",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Sales_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Shares",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                AccountId = table.Column<int>(type: "INTEGER", nullable: false),
                CurrencyId = table.Column<int>(type: "INTEGER", nullable: false),
                Amount = table.Column<decimal>(type: "TEXT", nullable: false),
                Remarks = table.Column<string>(type: "TEXT", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Shares", x => x.ID);
                table.ForeignKey(
                    name: "FK_Shares_Accounts_AccountId",
                    column: x => x.AccountId,
                    principalTable: "Accounts",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Shares_Currencies_CurrencyId",
                    column: x => x.CurrencyId,
                    principalTable: "Currencies",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Shares_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "SharesCalculators",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                StartDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                EndDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                Expences = table.Column<decimal>(type: "TEXT", nullable: false),
                OurLoans = table.Column<decimal>(type: "TEXT", nullable: false),
                OthersLoans = table.Column<decimal>(type: "TEXT", nullable: false),
                Purchases = table.Column<decimal>(type: "TEXT", nullable: false),
                Sales = table.Column<decimal>(type: "TEXT", nullable: false),
                SaleProfit = table.Column<decimal>(type: "TEXT", nullable: false),
                Saleries = table.Column<decimal>(type: "TEXT", nullable: false),
                Payables = table.Column<decimal>(type: "TEXT", nullable: false),
                Receivables = table.Column<decimal>(type: "TEXT", nullable: false),
                DividableAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                MainCurrencyId = table.Column<int>(type: "INTEGER", nullable: false),
                Remarks = table.Column<string>(type: "TEXT", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SharesCalculators", x => x.ID);
                table.ForeignKey(
                    name: "FK_SharesCalculators_Currencies_MainCurrencyId",
                    column: x => x.MainCurrencyId,
                    principalTable: "Currencies",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_SharesCalculators_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "MessageDetails",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                MessageId = table.Column<int>(type: "INTEGER", nullable: true),
                MessageText = table.Column<string>(type: "TEXT", nullable: false),
                IsRead = table.Column<bool>(type: "INTEGER", nullable: false),
                MessageType = table.Column<int>(type: "INTEGER", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MessageDetails", x => x.ID);
                table.ForeignKey(
                    name: "FK_MessageDetails_Messages_MessageId",
                    column: x => x.MessageId,
                    principalTable: "Messages",
                    principalColumn: "ID");
                table.ForeignKey(
                    name: "FK_MessageDetails_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Items",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                ImageName = table.Column<string>(type: "TEXT", nullable: false),
                NativeName = table.Column<string>(type: "TEXT", nullable: false),
                AliasName = table.Column<string>(type: "TEXT", nullable: false),
                SKU = table.Column<string>(type: "TEXT", nullable: false),
                SerialNumber = table.Column<string>(type: "TEXT", nullable: false),
                Description = table.Column<string>(type: "TEXT", nullable: false),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                MinimumQuantity = table.Column<decimal>(type: "TEXT", nullable: false),
                CategoryId = table.Column<int>(type: "INTEGER", nullable: false),
                UnitId = table.Column<int>(type: "INTEGER", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Items", x => x.ID);
                table.ForeignKey(
                    name: "FK_Items_Categories_CategoryId",
                    column: x => x.CategoryId,
                    principalTable: "Categories",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Items_Units_UnitId",
                    column: x => x.UnitId,
                    principalTable: "Units",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Items_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "SharesDividers",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Amount = table.Column<decimal>(type: "TEXT", nullable: false),
                ShareAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                Weight = table.Column<decimal>(type: "TEXT", nullable: false),
                Percentage = table.Column<decimal>(type: "TEXT", nullable: false),
                Remarks = table.Column<string>(type: "TEXT", nullable: false),
                AccountId = table.Column<int>(type: "INTEGER", nullable: false),
                ShareId = table.Column<int>(type: "INTEGER", nullable: true),
                CurrencyId = table.Column<int>(type: "INTEGER", nullable: false),
                SharesCalculatorID = table.Column<int>(type: "INTEGER", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SharesDividers", x => x.ID);
                table.ForeignKey(
                    name: "FK_SharesDividers_Accounts_AccountId",
                    column: x => x.AccountId,
                    principalTable: "Accounts",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_SharesDividers_Currencies_CurrencyId",
                    column: x => x.CurrencyId,
                    principalTable: "Currencies",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_SharesDividers_SharesCalculators_SharesCalculatorID",
                    column: x => x.SharesCalculatorID,
                    principalTable: "SharesCalculators",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_SharesDividers_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ItemsPrices",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                ItemID = table.Column<int>(type: "INTEGER", nullable: false),
                SalePrice = table.Column<decimal>(type: "TEXT", nullable: false),
                Remarks = table.Column<string>(type: "TEXT", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ItemsPrices", x => x.ID);
                table.ForeignKey(
                    name: "FK_ItemsPrices_Items_ItemID",
                    column: x => x.ItemID,
                    principalTable: "Items",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ItemsPrices_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "StockBalances",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Quantity = table.Column<decimal>(type: "TEXT", nullable: false),
                Remarks = table.Column<string>(type: "TEXT", nullable: false),
                WarehouseID = table.Column<int>(type: "INTEGER", nullable: false),
                ItemID = table.Column<int>(type: "INTEGER", nullable: false),
                PurchaseBaseCurrencyPrice = table.Column<decimal>(type: "TEXT", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StockBalances", x => x.ID);
                table.ForeignKey(
                    name: "FK_StockBalances_Items_ItemID",
                    column: x => x.ItemID,
                    principalTable: "Items",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_StockBalances_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_StockBalances_WareHouses_WarehouseID",
                    column: x => x.WarehouseID,
                    principalTable: "WareHouses",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UnitConversion",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                ItemID = table.Column<int>(type: "INTEGER", nullable: false),
                MainUnitId = table.Column<int>(type: "INTEGER", nullable: false),
                SubUnitID = table.Column<int>(type: "INTEGER", nullable: false),
                MainAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                SubAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                ExchangedAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                IsDefaultForSales = table.Column<bool>(type: "INTEGER", nullable: false),
                Remarks = table.Column<string>(type: "TEXT", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UnitConversion", x => x.ID);
                table.ForeignKey(
                    name: "FK_UnitConversion_Items_ItemID",
                    column: x => x.ItemID,
                    principalTable: "Items",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_UnitConversion_Units_MainUnitId",
                    column: x => x.MainUnitId,
                    principalTable: "Units",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_UnitConversion_Units_SubUnitID",
                    column: x => x.SubUnitID,
                    principalTable: "Units",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_UnitConversion_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PurchaseDetails",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                ItemID = table.Column<int>(type: "INTEGER", nullable: false),
                PurchaseID = table.Column<int>(type: "INTEGER", nullable: false),
                Quantity = table.Column<decimal>(type: "TEXT", nullable: false),
                PerPrice = table.Column<decimal>(type: "TEXT", nullable: false),
                TotalPrice = table.Column<decimal>(type: "TEXT", nullable: false),
                WarehouseID = table.Column<int>(type: "INTEGER", nullable: false),
                Remarks = table.Column<string>(type: "TEXT", nullable: false),
                UnitConversionID = table.Column<int>(type: "INTEGER", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PurchaseDetails", x => x.ID);
                table.ForeignKey(
                    name: "FK_PurchaseDetails_Items_ItemID",
                    column: x => x.ItemID,
                    principalTable: "Items",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PurchaseDetails_Purchases_PurchaseID",
                    column: x => x.PurchaseID,
                    principalTable: "Purchases",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PurchaseDetails_UnitConversion_UnitConversionID",
                    column: x => x.UnitConversionID,
                    principalTable: "UnitConversion",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PurchaseDetails_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PurchaseDetails_WareHouses_WarehouseID",
                    column: x => x.WarehouseID,
                    principalTable: "WareHouses",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "SalesDetails",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                ItemID = table.Column<int>(type: "INTEGER", nullable: false),
                StockItemId = table.Column<int>(type: "INTEGER", nullable: false),
                SaleID = table.Column<int>(type: "INTEGER", nullable: false),
                Quantity = table.Column<decimal>(type: "TEXT", nullable: false),
                PerPrice = table.Column<decimal>(type: "TEXT", nullable: false),
                TotalPrice = table.Column<decimal>(type: "TEXT", nullable: false),
                Profit = table.Column<decimal>(type: "TEXT", nullable: false),
                WarehouseID = table.Column<int>(type: "INTEGER", nullable: false),
                Remarks = table.Column<string>(type: "TEXT", nullable: false),
                UnitConversionID = table.Column<int>(type: "INTEGER", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SalesDetails", x => x.ID);
                table.ForeignKey(
                    name: "FK_SalesDetails_Items_ItemID",
                    column: x => x.ItemID,
                    principalTable: "Items",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_SalesDetails_Sales_SaleID",
                    column: x => x.SaleID,
                    principalTable: "Sales",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_SalesDetails_StockBalances_StockItemId",
                    column: x => x.StockItemId,
                    principalTable: "StockBalances",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_SalesDetails_UnitConversion_UnitConversionID",
                    column: x => x.UnitConversionID,
                    principalTable: "UnitConversion",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_SalesDetails_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_SalesDetails_WareHouses_WarehouseID",
                    column: x => x.WarehouseID,
                    principalTable: "WareHouses",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "StockTransactions",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Quantity = table.Column<decimal>(type: "TEXT", nullable: false),
                Remarks = table.Column<string>(type: "TEXT", nullable: false),
                UnitID = table.Column<int>(type: "INTEGER", nullable: false),
                TransactionID = table.Column<int>(type: "INTEGER", nullable: false),
                StockBalanceID = table.Column<int>(type: "INTEGER", nullable: false),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StockTransactions", x => x.ID);
                table.ForeignKey(
                    name: "FK_StockTransactions_StockBalances_StockBalanceID",
                    column: x => x.StockBalanceID,
                    principalTable: "StockBalances",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_StockTransactions_StockTransactionTypes_TransactionID",
                    column: x => x.TransactionID,
                    principalTable: "StockTransactionTypes",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_StockTransactions_UnitConversion_UnitID",
                    column: x => x.UnitID,
                    principalTable: "UnitConversion",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_StockTransactions_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.InsertData(
            table: "AccountTypes",
            columns: new[] { "ID", "Name" },
            values: new object[,]
            {
                { 1, "Vault" },
                { 2, "Bank" },
                { 3, "Cutomer" },
                { 4, "Supplier" },
                { 5, "Prosumer" },
                { 6, "Revenue" },
                { 7, "Expense" },
                { 8, "Contributor" },
                { 9, "Employee" },
                { 10, "Walkin" },
                { 11, "PurchaseExpense" },
                { 12, "Payable" },
                { 13, "Receivable" }
            });

        migrationBuilder.InsertData(
            table: "JournalEntryTransactionTypes",
            columns: new[] { "ID", "TypeName" },
            values: new object[,]
            {
                { 1, "اولنی بلانس" },
                { 2, "د اسعارو تبادله" },
                { 3, "نقد جمع" },
                { 4, "نقد منفي" },
                { 5, "فروش" },
                { 6, "خرید" },
                { 7, "خرید تغیر" },
                { 8, "فروش تغیر" },
                { 9, "فروش واپسي" },
                { 10, "خرید واپسي" },
                { 11, "د حسابونو تبادله" },
                { 12, "خرید مصرف" },
                { 13, "متفرقه عواید" },
                { 14, "مصارف" },
                { 15, "معاش" },
                { 16, "د ونډو وېش" }
            });

        migrationBuilder.InsertData(
            table: "Settings",
            columns: new[] { "Key", "Value" },
            values: new object[,]
            {
                { "", "" },
                { "InvoiceDate", "GREG" },
                { "InvoiceLanguage", "En" },
                { "NumberOfDecimalsAccounting", "2" },
                { "NumberOfDecimalsInventory", "2" },
                { "SaleInvoicePrintPageType", "A4" },
                { "SystemDate", "GREG" },
                { "SystemLanguage", "En" }
            });

        migrationBuilder.InsertData(
            table: "StockTransactionTypes",
            columns: new[] { "ID", "Name" },
            values: new object[,]
            {
                { 1, "ابتدایي موجودي" },
                { 2, "ګدام ته داخلول" },
                { 3, "له ګدام څخه ایستل" },
                { 4, "له ګدام څخه انتقال" },
                { 5, "خرید" },
                { 6, "خرید تغیر جمع" },
                { 7, "فروش" },
                { 8, "فروش واپسي" },
                { 9, "ضایعات" },
                { 10, "خرید واپسي" },
                { 11, "فروش تغیر" },
                { 12, "ګدام ته انتقال" },
                { 13, "خرید تغیر منفي" }
            });

        migrationBuilder.CreateIndex(
            name: "IX_AccountBalances_AccountID_CurrencyID",
            table: "AccountBalances",
            columns: new[] { "AccountID", "CurrencyID" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AccountBalances_CreatedByUserId",
            table: "AccountBalances",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_AccountBalances_CurrencyID",
            table: "AccountBalances",
            column: "CurrencyID");

        migrationBuilder.CreateIndex(
            name: "IX_AccountContacts_AccountID",
            table: "AccountContacts",
            column: "AccountID");

        migrationBuilder.CreateIndex(
            name: "IX_AccountContacts_CreatedByUserId",
            table: "AccountContacts",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Accounts_AccountTypeID",
            table: "Accounts",
            column: "AccountTypeID",
            unique: true,
            filter: "AccountTypeID IN (10, 12, 13)");

        migrationBuilder.CreateIndex(
            name: "IX_Accounts_CreatedByUserId",
            table: "Accounts",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Categories_CreatedByUserId",
            table: "Categories",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_CompanyInformations_CreatedByUserId",
            table: "CompanyInformations",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Currencies_CreatedByUserId",
            table: "Currencies",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_CurrencyExchanges_CreatedByUserId",
            table: "CurrencyExchanges",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_CurrencyExchanges_MainCurrencyID",
            table: "CurrencyExchanges",
            column: "MainCurrencyID");

        migrationBuilder.CreateIndex(
            name: "IX_CurrencyExchanges_SubCurrencyID",
            table: "CurrencyExchanges",
            column: "SubCurrencyID");

        migrationBuilder.CreateIndex(
            name: "IX_Items_CategoryId",
            table: "Items",
            column: "CategoryId");

        migrationBuilder.CreateIndex(
            name: "IX_Items_CreatedByUserId",
            table: "Items",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Items_UnitId",
            table: "Items",
            column: "UnitId");

        migrationBuilder.CreateIndex(
            name: "IX_ItemsPrices_CreatedByUserId",
            table: "ItemsPrices",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_ItemsPrices_ItemID",
            table: "ItemsPrices",
            column: "ItemID");

        migrationBuilder.CreateIndex(
            name: "IX_JournalEntries_AccountID_CurrencyID",
            table: "JournalEntries",
            columns: new[] { "AccountID", "CurrencyID" });

        migrationBuilder.CreateIndex(
            name: "IX_JournalEntries_CreatedByUserId",
            table: "JournalEntries",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_JournalEntries_CurrencyID",
            table: "JournalEntries",
            column: "CurrencyID");

        migrationBuilder.CreateIndex(
            name: "IX_JournalEntries_ReferencedAccountId",
            table: "JournalEntries",
            column: "ReferencedAccountId");

        migrationBuilder.CreateIndex(
            name: "IX_JournalEntries_TransactionTypeID",
            table: "JournalEntries",
            column: "TransactionTypeID");

        migrationBuilder.CreateIndex(
            name: "IX_MessageDetails_CreatedByUserId",
            table: "MessageDetails",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_MessageDetails_MessageId",
            table: "MessageDetails",
            column: "MessageId");

        migrationBuilder.CreateIndex(
            name: "IX_Messages_CreatedByUserId",
            table: "Messages",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Messages_ToUser",
            table: "Messages",
            column: "ToUser");

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseDetails_CreatedByUserId",
            table: "PurchaseDetails",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseDetails_ItemID",
            table: "PurchaseDetails",
            column: "ItemID");

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseDetails_PurchaseID",
            table: "PurchaseDetails",
            column: "PurchaseID");

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseDetails_UnitConversionID",
            table: "PurchaseDetails",
            column: "UnitConversionID");

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseDetails_WarehouseID",
            table: "PurchaseDetails",
            column: "WarehouseID");

        migrationBuilder.CreateIndex(
            name: "IX_Purchases_AccountID",
            table: "Purchases",
            column: "AccountID");

        migrationBuilder.CreateIndex(
            name: "IX_Purchases_CreatedByUserId",
            table: "Purchases",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Purchases_CurrencyID",
            table: "Purchases",
            column: "CurrencyID");

        migrationBuilder.CreateIndex(
            name: "IX_Salery_CreatedByUserId",
            table: "Salery",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Salery_EmployeeID",
            table: "Salery",
            column: "EmployeeID");

        migrationBuilder.CreateIndex(
            name: "IX_Salery_TreasureAccountID",
            table: "Salery",
            column: "TreasureAccountID");

        migrationBuilder.CreateIndex(
            name: "IX_Sales_AccountID",
            table: "Sales",
            column: "AccountID");

        migrationBuilder.CreateIndex(
            name: "IX_Sales_CreatedByUserId",
            table: "Sales",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Sales_CurrencyID",
            table: "Sales",
            column: "CurrencyID");

        migrationBuilder.CreateIndex(
            name: "IX_SalesDetails_CreatedByUserId",
            table: "SalesDetails",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_SalesDetails_ItemID",
            table: "SalesDetails",
            column: "ItemID");

        migrationBuilder.CreateIndex(
            name: "IX_SalesDetails_SaleID",
            table: "SalesDetails",
            column: "SaleID");

        migrationBuilder.CreateIndex(
            name: "IX_SalesDetails_StockItemId",
            table: "SalesDetails",
            column: "StockItemId");

        migrationBuilder.CreateIndex(
            name: "IX_SalesDetails_UnitConversionID",
            table: "SalesDetails",
            column: "UnitConversionID");

        migrationBuilder.CreateIndex(
            name: "IX_SalesDetails_WarehouseID",
            table: "SalesDetails",
            column: "WarehouseID");

        migrationBuilder.CreateIndex(
            name: "IX_Shares_AccountId",
            table: "Shares",
            column: "AccountId");

        migrationBuilder.CreateIndex(
            name: "IX_Shares_CreatedByUserId",
            table: "Shares",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Shares_CurrencyId",
            table: "Shares",
            column: "CurrencyId");

        migrationBuilder.CreateIndex(
            name: "IX_SharesCalculators_CreatedByUserId",
            table: "SharesCalculators",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_SharesCalculators_MainCurrencyId",
            table: "SharesCalculators",
            column: "MainCurrencyId");

        migrationBuilder.CreateIndex(
            name: "IX_SharesDividers_AccountId",
            table: "SharesDividers",
            column: "AccountId");

        migrationBuilder.CreateIndex(
            name: "IX_SharesDividers_CreatedByUserId",
            table: "SharesDividers",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_SharesDividers_CurrencyId",
            table: "SharesDividers",
            column: "CurrencyId");

        migrationBuilder.CreateIndex(
            name: "IX_SharesDividers_SharesCalculatorID",
            table: "SharesDividers",
            column: "SharesCalculatorID");

        migrationBuilder.CreateIndex(
            name: "IX_StockBalances_CreatedByUserId",
            table: "StockBalances",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_StockBalances_ItemID",
            table: "StockBalances",
            column: "ItemID");

        migrationBuilder.CreateIndex(
            name: "IX_StockBalances_WarehouseID",
            table: "StockBalances",
            column: "WarehouseID");

        migrationBuilder.CreateIndex(
            name: "IX_StockTransactions_CreatedByUserId",
            table: "StockTransactions",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_StockTransactions_StockBalanceID",
            table: "StockTransactions",
            column: "StockBalanceID");

        migrationBuilder.CreateIndex(
            name: "IX_StockTransactions_TransactionID",
            table: "StockTransactions",
            column: "TransactionID");

        migrationBuilder.CreateIndex(
            name: "IX_StockTransactions_UnitID",
            table: "StockTransactions",
            column: "UnitID");

        migrationBuilder.CreateIndex(
            name: "IX_UnitConversion_CreatedByUserId",
            table: "UnitConversion",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_UnitConversion_ItemID",
            table: "UnitConversion",
            column: "ItemID");

        migrationBuilder.CreateIndex(
            name: "IX_UnitConversion_MainUnitId",
            table: "UnitConversion",
            column: "MainUnitId");

        migrationBuilder.CreateIndex(
            name: "IX_UnitConversion_SubUnitID",
            table: "UnitConversion",
            column: "SubUnitID");

        migrationBuilder.CreateIndex(
            name: "IX_Units_CreatedByUserId",
            table: "Units",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_UserHistories_CreatedByUserId",
            table: "UserHistories",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_UserPermissions_CreatedByUserId",
            table: "UserPermissions",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_UserPermissions_PermissionId",
            table: "UserPermissions",
            column: "PermissionId");

        migrationBuilder.CreateIndex(
            name: "IX_WareHouses_CreatedByUserId",
            table: "WareHouses",
            column: "CreatedByUserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AccountBalances");

        migrationBuilder.DropTable(
            name: "AccountContacts");

        migrationBuilder.DropTable(
            name: "CompanyInformations");

        migrationBuilder.DropTable(
            name: "CurrencyExchanges");

        migrationBuilder.DropTable(
            name: "ItemsPrices");

        migrationBuilder.DropTable(
            name: "JournalEntries");

        migrationBuilder.DropTable(
            name: "MessageDetails");

        migrationBuilder.DropTable(
            name: "PurchaseDetails");

        migrationBuilder.DropTable(
            name: "Salery");

        migrationBuilder.DropTable(
            name: "SalesDetails");

        migrationBuilder.DropTable(
            name: "Settings");

        migrationBuilder.DropTable(
            name: "Shares");

        migrationBuilder.DropTable(
            name: "SharesDividers");

        migrationBuilder.DropTable(
            name: "StockTransactions");

        migrationBuilder.DropTable(
            name: "UserHistories");

        migrationBuilder.DropTable(
            name: "UserPermissions");

        migrationBuilder.DropTable(
            name: "JournalEntryTransactionTypes");

        migrationBuilder.DropTable(
            name: "Messages");

        migrationBuilder.DropTable(
            name: "Purchases");

        migrationBuilder.DropTable(
            name: "Sales");

        migrationBuilder.DropTable(
            name: "SharesCalculators");

        migrationBuilder.DropTable(
            name: "StockBalances");

        migrationBuilder.DropTable(
            name: "StockTransactionTypes");

        migrationBuilder.DropTable(
            name: "UnitConversion");

        migrationBuilder.DropTable(
            name: "Permissions");

        migrationBuilder.DropTable(
            name: "Accounts");

        migrationBuilder.DropTable(
            name: "Currencies");

        migrationBuilder.DropTable(
            name: "WareHouses");

        migrationBuilder.DropTable(
            name: "Items");

        migrationBuilder.DropTable(
            name: "AccountTypes");

        migrationBuilder.DropTable(
            name: "Categories");

        migrationBuilder.DropTable(
            name: "Units");

        migrationBuilder.DropTable(
            name: "Users");
    }
}
