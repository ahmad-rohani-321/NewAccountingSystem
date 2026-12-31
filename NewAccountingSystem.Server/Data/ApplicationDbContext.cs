using NewAccountingSystem.Server.Models.Inventory;
using NewAccountingSystem.Server.Models.Identity;
using Microsoft.EntityFrameworkCore;
using NewAccountingSystem.Server.Models.Settings;
using NewAccountingSystem.Server.Models.Accounts;
using NewAccountingSystem.Server.Models.Accounting;
using NewAccountingSystem.Server.Models.Purchase;
using NewAccountingSystem.Server.Models.Sales;
using NewAccountingSystem.Server.Models.Shares;
using System.Security.Claims;
using NewAccountingSystem.Server.Models.Messaging;

namespace NewAccountingSystem.Server.Data
{
    public class ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options) : DbContext(options)
    {

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            
            modelBuilder.Entity<Settings>().HasData(
                new Settings
                {
                    Key = "SystemLanguage",
                    Value = "En" // En for English, Ps for Pashto, Dr for Dari
                }, 
                new Settings
                {
                    Key = "InvoiceLanguage",
                    Value = "En" // En for English, Ps for Pashto, Dr for Dari
                }, 
                new Settings
                {
                    Key = "SystemDate",
                    Value = "GREG" // GREG for Gregorian, HJ for Hijri
                }, 
                new Settings
                {
                    Key = "InvoiceDate",
                    Value = "GREG" // GREG for Gregorian, HJ for Hijri
                }, 
                new Settings
                {
                    Key = "SaleInvoicePrintPageType",
                    Value = "A4" // A4 for A4, Thermal
                }, 
                new Settings()
                {
                    Key = "NumberOfDecimalsAccounting",
                    Value = "2" // e.g 12.52
                }, 
                new Settings()
                {
                    Key = "NumberOfDecimalsInventory",
                    Value = "2" // e.g 12.52
                }, 
                new Settings
                {
                    Key = "UseArabicNumbers",
                    Value = "false" // this is true or false (false 123), true (۱۲۳)
                }
            );

            modelBuilder.Entity<StockTransactionType>().HasData(
                new StockTransactionType
                {
                    ID = 1,
                    Name = "ابتدایي موجودي",
                },
                new StockTransactionType
                {
                    ID = 2,
                    Name = "ګدام ته داخلول",
                },

                new StockTransactionType
                {
                    ID = 3,
                    Name = "له ګدام څخه ایستل",
                },

                new StockTransactionType
                {
                    ID = 4,
                    Name = "له ګدام څخه انتقال",
                },

                new StockTransactionType
                {
                    ID = 5,
                    Name = "خرید",
                },

                new StockTransactionType
                {
                    ID = 6,
                    Name = "خرید تغیر جمع",
                },

                new StockTransactionType
                {
                    ID = 7,
                    Name = "فروش",
                },

                new StockTransactionType
                {
                    ID = 8,
                    Name = "فروش واپسي",
                },

                new StockTransactionType
                {
                    ID = 9,
                    Name = "ضایعات",
                },

                new StockTransactionType
                {
                    ID = 10,
                    Name = "خرید واپسي"
                },

                new StockTransactionType
                {
                    ID = 11,
                    Name = "فروش تغیر"
                },
                new StockTransactionType
                {
                    ID = 12,
                    Name = "ګدام ته انتقال"
                },
                new StockTransactionType
                {
                    ID = 13,
                    Name = "خرید تغیر منفي"
                }
            );

            modelBuilder.Entity<AccountType>().HasData(
                new AccountType() // done
                {
                    ID = 1,
                    Name = "Vault"
                },
                new AccountType() // done
                {
                    ID = 2,
                    Name = "Bank"
                },
                new AccountType() // done
                {
                    ID = 3,
                    Name = "Cutomer"
                },
                new AccountType() // done
                {
                    ID = 4,
                    Name = "Supplier"
                },
                new AccountType() // done
                {
                    ID = 5,
                    Name = "Prosumer" // some one who is both customer and supplier
                },
                new AccountType() // done
                {
                    ID = 6,
                    Name = "Revenue"
                },
                new AccountType() // done
                {
                    ID = 7,
                    Name = "Expense"
                },
                new AccountType()
                {
                    ID = 8,
                    Name = "Contributor"
                },
                new AccountType() // done
                {
                    ID = 9,
                    Name = "Employee"
                },
                new AccountType()  // just for walkin accounts
                {
                    ID = 10,
                    Name = "Walkin"
                },

                new AccountType() 
                {
                    ID = 11,
                    Name = "PurchaseExpense"
                }, 

                new AccountType() 
                {
                    ID = 12,
                    Name = "Payable"
                }, 

                new AccountType() 
                {
                    ID = 13,
                    Name = "Receivable"
                }
            );

            modelBuilder.Entity<JournalTransactionType>().HasData(
                new JournalTransactionType()
                {
                    ID = 1,
                    TypeName = "اولنی بلانس"
                },
                new JournalTransactionType()
                {
                    ID = 2,
                    TypeName = "د اسعارو تبادله"
                },
                new JournalTransactionType()
                {
                    ID = 3,
                    TypeName = "نقد جمع"
                },
                new JournalTransactionType()
                {
                    ID = 4,
                    TypeName = "نقد منفي"
                },
                new JournalTransactionType()
                {
                    ID = 5,
                    TypeName = "فروش"
                },
                new JournalTransactionType()
                {
                    ID = 6,
                    TypeName = "خرید"
                },
                new JournalTransactionType()
                {
                    ID = 7,
                    TypeName = "خرید تغیر"
                },
                new JournalTransactionType()
                {
                    ID = 8,
                    TypeName = "فروش تغیر"
                },
                new JournalTransactionType()
                {
                    ID = 9,
                    TypeName = "فروش واپسي"
                },
                new JournalTransactionType()
                {
                    ID = 10,
                    TypeName = "خرید واپسي"
                },
                new JournalTransactionType()
                {
                    ID = 11,
                    TypeName = "د حسابونو تبادله"
                },

                new JournalTransactionType()
                {
                    ID = 12,
                    TypeName = "خرید مصرف"
                },
                new JournalTransactionType()
                {
                    ID = 13,
                    TypeName = "متفرقه عواید"
                },
                new JournalTransactionType()
                {
                    ID = 14,
                    TypeName = "مصارف"
                }, 
                new JournalTransactionType()
                {
                    ID = 15,
                    TypeName = "معاش"
                },
                new JournalTransactionType()
                {
                    ID = 16,
                    TypeName = "د ونډو وېش"
                }
            );
        }

        public DbSet<User> Users => Set<User>();
        public DbSet<Permission> Permissions => Set<Permission>();
        public DbSet<UserPermission> UserPermissions => Set<UserPermission>();
        public DbSet<UserHistory> UserHistories => Set<UserHistory>();
        public DbSet<Settings> Settings => Set<Settings>();

        #region Inventory
        public DbSet<Category> Categories { get; set; } = default!;
        public DbSet<Unit> Units { get; set; } = default!;
        public DbSet<WareHouse> WareHouses { get; set; } = default!;
        public DbSet<Item> Items { get; set; } = default!;
        public DbSet<UnitConversion> UnitConversion { get; set; } = default!;
        public DbSet<StockBalance> StockBalances { get; set; } = default!;
        public DbSet<StockTransactionType> StockTransactionTypes { get; set; } = default!;
        public DbSet<StockTransactions> StockTransactions { get; set; } = default!;
        public DbSet<ItemPrice> ItemsPrices { get; set; } = default!;
        #endregion

        #region Accounting
        public DbSet<JournalEntry> JournalEntries { get; set; }
        public DbSet<JournalTransactionType> JournalEntryTransactionTypes { get; set; }
        public DbSet<MonthlySalery> Salery { get; set; }
        #endregion

        #region Settings
        public DbSet<Currency> Currencies { get; set; }
        public DbSet<CurrencyExchange> CurrencyExchanges { get; set; }
        #endregion

        #region Account
        public DbSet<AccountType> AccountTypes { get; set; }
        public DbSet<Account> Accounts { get; set; }
        public DbSet<AccountContacts> AccountContacts { get; set; }
        public DbSet<AccountBalance> AccountBalances { get; set; }
        #endregion

        #region Shares
        public DbSet<Share> Shares { get; set; }
        public DbSet<SharesCalculator> SharesCalculators { get; set; }
        public DbSet<SharesDivider> SharesDividers { get; set; }
        #endregion

        #region Purchase
        public DbSet<Purchase> Purchases { get; set; }
        public DbSet<PurchaseDetails> PurchaseDetails { get; set; }
        
        #endregion

        #region Sales
        public DbSet<Sales> Sales { get; set; }
        public DbSet<SaleDetails> SalesDetails { get; set; }
        #endregion

        #region Settings
        public DbSet<CompanyInformation> CompanyInformations { get; set; }
        #endregion

        #region Messaging
        public DbSet<Messages> Messages { get; set; }
        public DbSet<MessageDetails> MessageDetails { get; set; }
        #endregion
    }
}
