USE plannex_db;
SET FOREIGN_KEY_CHECKS=0;

-- 1. Remove roles
DELETE FROM user_roles WHERE user_id = 43;

-- 2. Remove applications where user is the vendor
DELETE FROM event_applications WHERE vendor_id = 43;

-- 3. Remove applications for events created by this user
DELETE FROM event_applications WHERE event_id IN (SELECT id FROM events WHERE client_id = 43 OR vendor_id = 43);

-- 4. Remove bookings made by this user
DELETE FROM bookings WHERE user_id = 43;

-- 5. Remove bookings for events created by this user
DELETE FROM bookings WHERE event_id IN (SELECT id FROM events WHERE client_id = 43 OR vendor_id = 43);

-- 6. Remove events created by or assigned to this user
DELETE FROM events WHERE client_id = 43 OR vendor_id = 43;

-- 7. Finally remove the user
DELETE FROM users WHERE id = 43;

SET FOREIGN_KEY_CHECKS=1;
