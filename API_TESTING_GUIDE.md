> Historical submission notes: this document describes an earlier branch and may be outdated. For current setup and features, use `InventorySalesManagement.Api/README.md` and `Database/InventorySalesDatabase/README.md`.

# Suppliers and Stock Receiving API - Testing Guide

## Overview
The Suppliers and Stock Receiving feature has been successfully implemented in the Web API with full CRUD operations for suppliers and stock receipt management. All endpoints are protected with Administrator-only authorization.

## API Server Information
- **Base URL**: http://localhost:5161
- **HTTPS URL**: https://localhost:7161
- **Swagger UI**: http://localhost:5161/swagger/index.html
- **API Prefix**: `/api/`

## Authentication
All endpoints require:
- User to be logged in (cookie-based authentication)
- User to have the "Administrator" role
- Valid user status in the database

## Endpoints

### 1. Suppliers Management (`/api/suppliers`)

#### 1.1 GET - List/Search Suppliers
- **Endpoint**: `GET /api/suppliers`
- **Query Parameter**: `search` (optional) - Search by name, phone, or email
- **Response**: Array of supplier objects
- **Test Example**:
  ```
  GET /api/suppliers
  GET /api/suppliers?search=Ahmed
  ```

#### 1.2 GET - Get Supplier by ID
- **Endpoint**: `GET /api/suppliers/{id}`
- **Path Parameter**: `id` - Supplier ID
- **Response**: Single supplier object or 404 if not found
- **Test Example**:
  ```
  GET /api/suppliers/1
  ```

#### 1.3 POST - Create New Supplier
- **Endpoint**: `POST /api/suppliers`
- **Request Body**:
  ```json
  {
	"supplierName": "Ahmed Trading Company",
	"phone": "0712345678",
	"email": "info@ahmed.com",
	"address": "Kigali, Rwanda",
	"isActive": true
  }
  ```
- **Required Field**: `supplierName`
- **Optional Fields**: `phone`, `email`, `address`
- **Response**: 201 Created with new supplier ID
- **Validations**:
  - Supplier name is required and max 150 characters
  - Email must be valid format
  - Phone max 30 characters
  - Address max 250 characters

#### 1.4 PUT - Edit Supplier
- **Endpoint**: `PUT /api/suppliers/{id}`
- **Path Parameter**: `id` - Supplier ID
- **Request Body**: Same as POST
- **Response**: 200 OK with success message
- **Validations**: Same as POST

#### 1.5 PUT - Toggle Supplier Status
- **Endpoint**: `PUT /api/suppliers/{id}/toggle-status`
- **Path Parameter**: `id` - Supplier ID
- **Response**: 200 OK with new active status
- **Test Example**:
  ```
  PUT /api/suppliers/1/toggle-status
  Response: { "message": "Supplier deactivated successfully.", "isActive": false }
  ```

---

### 2. Stock Receipts (`/api/receipts`)

#### 2.1 GET - List Active Suppliers (for Receipt Form)
- **Endpoint**: `GET /api/receipts/suppliers`
- **Response**: Array of active suppliers
- **Response Example**:
  ```json
  [
	{ "supplierId": 1, "supplierName": "Ahmed Trading" },
	{ "supplierId": 2, "supplierName": "Tech Supplies Ltd" }
  ]
  ```

#### 2.2 GET - List Active Products (for Receipt Form)
- **Endpoint**: `GET /api/receipts/products`
- **Response**: Array of active products
- **Response Example**:
  ```json
  [
	{
	  "productId": 1,
	  "productName": "Laptop Dell XPS",
	  "unit": "pieces",
	  "categoryName": "Electronics"
	}
  ]
  ```

#### 2.3 POST - Create Stock Receipt
- **Endpoint**: `POST /api/receipts`
- **Request Body**:
  ```json
  {
	"supplierId": 1,
	"items": [
	  {
		"productId": 1,
		"quantity": 10,
		"unitCost": 500000,
		"expiryDate": "2027-12-31"
	  },
	  {
		"productId": 2,
		"quantity": 20,
		"unitCost": 45000,
		"expiryDate": null
	  }
	],
	"notes": "Urgent delivery for office restock"
  }
  ```
- **Response**: 201 Created with receipt ID
- **Validations**:
  - Supplier must exist and be active
  - At least one product line required
  - Max 100 product lines
  - Quantity must be > 0
  - Unit cost must be >= 0
  - Cannot add same product twice (create separate receipts)
  - Products must be active and exist
  - No duplicate products in one receipt

#### 2.4 GET - List Receipt History
- **Endpoint**: `GET /api/receipts`
- **Response**: Array of all receipts ordered by date (newest first)
- **Response Example**:
  ```json
  [
	{
	  "stockReceiptId": 1,
	  "supplierName": "Ahmed Trading",
	  "receivedByName": "John Admin",
	  "receivedAt": "2024-12-20T14:30:00",
	  "notes": "Urgent delivery"
	}
  ]
  ```

#### 2.5 GET - Get Receipt Details
- **Endpoint**: `GET /api/receipts/{id}`
- **Path Parameter**: `id` - Stock Receipt ID
- **Response**: Receipt with all lines and batch information
- **Response Example**:
  ```json
  {
	"stockReceiptId": 1,
	"supplierName": "Ahmed Trading",
	"receivedByName": "John Admin",
	"receivedAt": "2024-12-20T14:30:00",
	"notes": "Urgent delivery",
	"lines": [
	  {
		"stockBatchId": 1,
		"productName": "Laptop Dell XPS",
		"quantityReceived": 10,
		"quantityRemaining": 8,
		"unitCost": 500000,
		"expiryDate": "2027-12-31",
		"isExpired": false
	  }
	]
  }
  ```

---

### 3. Stock Batches View (`/api/batches`)

#### 3.1 GET - List All Stock Batches
- **Endpoint**: `GET /api/batches`
- **Response**: Array of all batches with inventory tracking
- **Response Example**:
  ```json
  [
	{
	  "stockBatchId": 1,
	  "productName": "Laptop Dell XPS",
	  "supplierName": "Ahmed Trading",
	  "stockReceiptId": 1,
	  "quantityReceived": 10,
	  "quantityRemaining": 8,
	  "unitCost": 500000,
	  "expiryDate": "2027-12-31",
	  "isExpired": false
	}
  ]
  ```
- **Note**: Batches are ordered by (no expiry first, then by expiry date ascending)

---

## Test Scenarios

### Scenario 1: Create Supplier and Record Delivery
1. Create supplier: POST `/api/suppliers` with name "New Supplier Ltd"
2. Get the new supplier ID from response
3. Create a receipt: POST `/api/receipts` with that supplier ID
4. View receipt details: GET `/api/receipts/{receiptId}`
5. View batch inventory: GET `/api/batches`

### Scenario 2: Multiple Products with Different Expiry Dates
1. Create receipt with 3 product lines:
   - Product 1: 10 units, expiry 2027-12-31
   - Product 2: 20 units, expiry 2025-06-30
   - Product 3: 5 units, no expiry date
2. View batches in GET `/api/batches` (verify sorting)
3. Check receipt details in GET `/api/receipts/{receiptId}`

### Scenario 3: Invalid Input Tests
1. POST receipt without supplier: Expect 400 - "Please select a valid supplier"
2. POST receipt with 0 quantity: Expect 400 - "Quantities must be greater than zero"
3. POST receipt with negative cost: Expect 400 - "Unit cost cannot be negative"
4. POST receipt with duplicate products: Expect 400 - "Cannot add same product twice"
5. Create supplier with empty name: Expect 400 - "Supplier name is required"
6. Create supplier with invalid email: Expect 400 - "Enter a valid email address"

### Scenario 4: Supplier Status Management
1. Create a supplier: POST `/api/suppliers`
2. Get supplier status: GET `/api/suppliers/{id}` (should be isActive: true)
3. Toggle status: PUT `/api/suppliers/{id}/toggle-status`
4. Verify status changed: GET `/api/suppliers/{id}` (should be isActive: false)
5. Try to create receipt with inactive supplier: Expect 400 - "Supplier is unavailable"

### Scenario 5: Database Verification
1. Create receipt with multiple products
2. Open SQL Server Management Studio
3. Query:
   - `SELECT * FROM dbo.StockReceipts` - Verify receipt recorded
   - `SELECT * FROM dbo.StockBatches` - Verify all batches created with correct quantities
   - Verify `QuantityRemaining` equals `QuantityReceived` for new receipts (no sales yet)

---

## Error Handling

All endpoints return:
- **200 OK**: Successful GET operations
- **201 Created**: Successful POST operations
- **400 Bad Request**: Validation errors with message explaining the issue
- **401 Unauthorized**: User not authenticated
- **403 Forbidden**: User not Administrator role
- **404 Not Found**: Resource not found
- **500 Internal Server Error**: Database or server error

Error Response Format:
```json
{
  "message": "Descriptive error message"
}
```

---

## Authorization

All endpoints require `[Authorize(Roles = "Administrator")]`

Test steps:
1. Without login: Should get 401 Unauthorized
2. With Staff role: Should get 403 Forbidden
3. With Administrator role: Should work normally

---

## Field Validations

### Supplier
- **SupplierName**: Required, max 150 characters
- **Phone**: Optional, max 30 characters
- **Email**: Optional, must be valid email format, max 150 characters
- **Address**: Optional, max 250 characters
- **IsActive**: Boolean (default: true)

### Receipt
- **SupplierId**: Required, must exist and be active
- **Items**: Required array, 1-100 items
  - ProductId: Required, must exist and be active
  - Quantity: Required, must be > 0 and <= 1,000,000
  - UnitCost: Required, must be >= 0
  - ExpiryDate: Optional date

### Stock Batch
- Each received product line creates one batch
- Tracking: QuantityReceived vs QuantityRemaining
- Expiry: Can be null (no expiry) or future date
- Sorted by: No expiry first, then by expiry date ascending

---

## Performance Notes

- Receipt creation is **transactional**: all batches created or none
- Supplier search is **case-insensitive** and searches: name, phone, email
- Batch sorting by expiry optimizes for sales (picks no-expiry first, then soonest expiry)
- Database lock prevents concurrent receipt/sale conflicts

---

## Next Steps After Testing

1. **Manual Testing**: Use Swagger UI to test all endpoints
2. **SSMS Verification**: Verify records in database tables
3. **Integration Tests**: Test with sales and inventory features
4. **Role Testing**: Verify Administrator-only access
5. **UI Development**: Build HTML/JavaScript frontend for web or mobile
6. **Performance Testing**: Load test with multiple concurrent receipts
