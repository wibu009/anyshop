-- Checks that the books of a shop add up. It only reads. Any difference is an error.
DO $$
DECLARE
    problem text;
BEGIN
    SELECT string_agg(name || ': ' || wrong, ', ') INTO problem FROM (
        SELECT 'stock levels that differ from the ledger' AS name, count(*) AS wrong FROM (
            SELECT variant_id, location_id, sum(quantity) AS quantity FROM stock_movements GROUP BY variant_id, location_id) m
            FULL JOIN stock_levels l USING (variant_id, location_id) WHERE coalesce(m.quantity, 0) <> coalesce(l.on_hand, 0)
        UNION ALL
        SELECT 'goods on their way that no transfer has, or the other way round', count(*) FROM (
            SELECT variant_id, sum(quantity) AS quantity FROM stock_transfer_lines l JOIN stock_transfers t ON t.id = l.stock_transfer_id
                WHERE t.closed_at IS NULL GROUP BY variant_id) t
            FULL JOIN (SELECT variant_id, on_hand FROM stock_levels WHERE location_id = '00000000-0000-0000-0000-000000000001') l USING (variant_id)
            WHERE coalesce(t.quantity, 0) <> coalesce(l.on_hand, 0)
        UNION ALL
        SELECT 'reserved goods that no order holds', count(*) FROM (
            SELECT variant_id, location_id, sum(quantity) AS quantity FROM stock_reservations WHERE closed_at IS NULL GROUP BY variant_id, location_id) r
            FULL JOIN stock_levels l USING (variant_id, location_id) WHERE coalesce(r.quantity, 0) <> coalesce(l.reserved, 0)
        UNION ALL
        SELECT 'serial numbers that differ from the stock level', count(*) FROM (
            SELECT variant_id, location_id, count(*) FILTER (WHERE status IN ('InStock', 'Reserved')) AS pieces FROM stock_units GROUP BY variant_id, location_id) u
            JOIN stock_levels l USING (variant_id, location_id) WHERE u.pieces <> l.on_hand
        UNION ALL
        SELECT 'orders whose lines do not add up', count(*) FROM orders o
            WHERE o.total <> o.delivery_fee + (SELECT coalesce(sum(line_total), 0) FROM order_lines WHERE order_id = o.id)
        UNION ALL
        SELECT 'orders with more refunds than payments', count(*) FROM orders o
            WHERE (SELECT coalesce(sum(amount), 0) FROM refunds WHERE order_id = o.id)
                > (SELECT coalesce(sum(amount), 0) FROM payments WHERE order_id = o.id)
        UNION ALL
        SELECT 'order lines with more returned than sold', count(*) FROM order_lines l
            WHERE l.quantity < (SELECT coalesce(sum(quantity), 0) FROM return_lines WHERE order_line_id = l.id)
        UNION ALL
        SELECT 'orders that owe another amount than their money and goods say', count(*) FROM orders o
            CROSS JOIN LATERAL (SELECT
                (SELECT coalesce(sum(amount), 0) FROM payments WHERE order_id = o.id) AS paid,
                (SELECT coalesce(sum(amount), 0) FROM refunds WHERE order_id = o.id) AS refunded,
                (SELECT coalesce(sum(l.amount), 0) FROM return_lines l JOIN returns r ON r.id = l.return_id WHERE r.order_id = o.id) AS returned) m
            WHERE (o.channel = 'Online' OR EXISTS (SELECT 1 FROM returns r WHERE r.order_id = o.id))
                AND o.owed <> greatest(0, m.paid - m.refunded - CASE WHEN o.status = 'Cancelled' THEN 0 ELSE o.total - m.returned END)
        UNION ALL
        SELECT 'online orders that hold other goods than they wait for', count(*) FROM orders o
            WHERE (CASE WHEN o.channel = 'Online' AND o.status = 'Confirmed' AND o.fulfillment_status = 'Unfulfilled'
                    -- A bundle holds its parts (rule 2.17).
                    THEN (SELECT coalesce(sum(l.quantity * CASE t.tracking_mode WHEN 'Bundle' THEN (SELECT coalesce(sum((i->>'amount')::numeric), 0) FROM jsonb_array_elements(l.ingredients) i WHERE i->>'part' IS NOT NULL) ELSE 1 END), 0)
                        FROM order_lines l JOIN variants v ON v.id = l.variant_id JOIN products p ON p.id = v.product_id
                        JOIN product_types t ON t.id = p.product_type_id WHERE l.order_id = o.id AND t.tracking_mode <> 'None') ELSE 0 END)
                <> (SELECT coalesce(sum(quantity), 0) FROM stock_reservations WHERE order_id = o.id AND closed_at IS NULL)
        UNION ALL
        SELECT 'pieces that are free although an order waits for them, or the other way round', count(*) FROM stock_units u
            LEFT JOIN stock_reservations r ON r.unit_id = u.id AND r.closed_at IS NULL
            WHERE (u.status = 'Reserved' AND r.order_id IS DISTINCT FROM u.order_id) OR (u.status = 'InStock' AND r.id IS NOT NULL AND r.location_id = u.location_id)
        UNION ALL
        SELECT 'cash that the books moved but a drawer did not, or by another amount', count(*) FROM
            (SELECT id, cash_shift_id, CASE WHEN kind IN ('BankToCash', 'SupplierRefund') THEN amount ELSE -amount END AS amount FROM money_moves WHERE cash_shift_id IS NOT NULL
                UNION ALL SELECT id, cash_shift_id, -total FROM expenses WHERE cash_shift_id IS NOT NULL) b
            LEFT JOIN cash_movements m ON m.id = b.id AND m.cash_shift_id = b.cash_shift_id
            WHERE b.amount IS DISTINCT FROM CASE WHEN m.kind = 'Added' THEN m.amount ELSE -m.amount END
        UNION ALL
        SELECT 'goods receipts that say they were paid without a payment', count(*) FROM goods_receipts r
            WHERE r.paid_from IN ('Bank', 'Drawer', 'Owner') AND EXISTS (SELECT 1 FROM goods_receipt_lines WHERE goods_receipt_id = r.id AND quantity * unit_cost >= 1)
                AND NOT EXISTS (SELECT 1 FROM money_moves m WHERE m.id = r.id)
        UNION ALL
        SELECT 'customers who owe another amount than their money and goods say', count(*) FROM orders o
            CROSS JOIN LATERAL (SELECT
                (SELECT coalesce(sum(amount), 0) FROM payments WHERE order_id = o.id) AS paid,
                (SELECT coalesce(sum(amount), 0) FROM refunds WHERE order_id = o.id) AS refunded,
                (SELECT coalesce(sum(l.amount), 0) FROM return_lines l JOIN returns r ON r.id = l.return_id WHERE r.order_id = o.id) AS returned) m
            WHERE o.due <> CASE WHEN o.customer_id IS NULL THEN 0 ELSE greatest(0, o.total - m.returned - m.paid + m.refunded) END
                OR (o.channel = 'Counter' AND (o.status = 'Completed') <> (o.due = 0))
        UNION ALL
        SELECT 'orders whose points differ from the points of their customer', count(*) FROM orders o
            WHERE o.points_spent <> (SELECT coalesce(-sum(points), 0) FROM point_moves WHERE order_id = o.id AND kind = 'Spent')
                OR (SELECT coalesce(sum(points), 0) FROM point_moves WHERE order_id = o.id AND kind IN ('Earned', 'TakenBack')) < 0
                OR (SELECT coalesce(sum(points), 0) FROM point_moves WHERE order_id = o.id AND kind IN ('Spent', 'GivenBack')) > 0
        UNION ALL
        SELECT 'gift cards with less than nothing on them', count(*) FROM (SELECT gift_card_id FROM gift_card_moves GROUP BY gift_card_id HAVING sum(amount) < 0) c
        UNION ALL
        SELECT 'money of orders that a gift card does not have, or the other way round', count(*) FROM
            (SELECT id, order_id, -amount AS amount FROM payments WHERE method = 'GiftCard' UNION ALL SELECT id, order_id, amount FROM refunds WHERE method = 'GiftCard') o
            FULL JOIN (SELECT id, order_id, amount FROM gift_card_moves WHERE kind IN ('Spent', 'GivenBack')) c USING (id)
            WHERE (o.order_id, o.amount) IS DISTINCT FROM (c.order_id, c.amount)
        UNION ALL
        SELECT 'cash of gift cards that a drawer does not have, or by another amount', count(*) FROM gift_card_moves c
            LEFT JOIN cash_movements m ON m.id = c.id AND m.cash_shift_id = c.cash_shift_id
            WHERE c.cash <> 0 AND c.cash IS DISTINCT FROM CASE WHEN m.kind = 'Added' THEN m.amount ELSE -m.amount END
        UNION ALL
        SELECT 'approved refunds without the same amount paid back', count(*) FROM refund_requests q
            LEFT JOIN refunds r ON r.id = q.id WHERE q.status = 'Approved' AND r.amount IS DISTINCT FROM q.amount
        UNION ALL
        SELECT 'online payments that the books do not have, or the other way round', count(*) FROM
            (SELECT id, received_amount FROM gateway_payments WHERE status = 'Paid' AND order_id IS NOT NULL) g
            FULL JOIN (SELECT id, amount FROM payments WHERE method = 'Gateway') p USING (id) WHERE g.received_amount IS DISTINCT FROM p.amount
        UNION ALL
        SELECT 'online refunds that the books do not have, or the other way round', count(*) FROM
            (SELECT id, amount FROM gateway_refunds WHERE status = 'Done') g
            FULL JOIN (SELECT id, amount FROM refunds WHERE method = 'Gateway') r USING (id) WHERE g.amount IS DISTINCT FROM r.amount
        UNION ALL
        SELECT 'payouts of carriers that do not match their payments', count(*) FROM delivery_settlements s
            WHERE s.expected <> (SELECT coalesce(sum(p.amount), 0) FROM delivery_settlement_payments x JOIN payments p ON p.id = x.payment_id
                WHERE x.settlement_id = s.id) - (SELECT coalesce(sum(r.amount), 0) FROM delivery_settlement_refunds x JOIN refunds r ON r.id = x.refund_id WHERE x.settlement_id = s.id)
        UNION ALL
        SELECT 'orders that wait for a carrier without a pick-up, or the other way round', count(*) FROM orders o
            WHERE o.is_booked <> EXISTS (SELECT 1 FROM carrier_bookings b WHERE b.order_id = o.id AND b.status IN ('Waiting', 'Booked', 'Cancelling'))
        UNION ALL
        SELECT 'pick-ups that do not match their shipment', count(*) FROM carrier_bookings b LEFT JOIN shipments s ON s.id = b.shipment_id
            WHERE (b.status = 'Gone') <> (b.shipment_id IS NOT NULL) OR s.order_id <> b.order_id OR s.to_collect <> b.to_collect
        UNION ALL
        SELECT 'batches that do not match their ledger', count(*) FROM stock_batches b
            WHERE b.on_hand <> (SELECT coalesce(sum(m.quantity), 0) FROM stock_movements m WHERE m.batch_id = b.id)
                OR EXISTS (SELECT 1 FROM stock_movements m WHERE m.batch_id = b.id AND (m.variant_id, m.location_id) <> (b.variant_id, b.location_id))
        UNION ALL
        SELECT 'stock of products with batches that is in no batch', count(*) FROM stock_levels l JOIN variants v ON v.id = l.variant_id JOIN products p ON p.id = v.product_id JOIN product_types t ON t.id = p.product_type_id
            WHERE t.tracking_mode = 'Batch' AND l.on_hand <> (SELECT coalesce(sum(b.on_hand), 0) FROM stock_batches b WHERE b.variant_id = l.variant_id AND b.location_id = l.location_id)
        UNION ALL
        SELECT 'offline sales that are recorded without an order', count(*) FROM offline_sales s
            WHERE (s.status = 'Recorded') <> EXISTS (SELECT 1 FROM orders o WHERE o.id = s.id)
        UNION ALL
        SELECT 'tabs that are closed with something open, or the other way round', count(*) FROM tabs t
            WHERE (t.closed_at IS NULL) <> EXISTS (SELECT 1 FROM tab_lines l WHERE l.tab_id = t.id AND l.quantity > l.cancelled + l.paid)
        UNION ALL
        SELECT 'tabs that were paid without an order', count(*) FROM tabs t
            WHERE EXISTS (SELECT 1 FROM tab_lines l WHERE l.tab_id = t.id AND l.paid > 0) <> EXISTS (SELECT 1 FROM orders o WHERE o.tab_id = t.id)
        UNION ALL
        SELECT 'lines of tabs that came off without a record, or the other way round', count(*) FROM tab_lines l
            WHERE l.cancelled <> (SELECT coalesce(sum(r.quantity), 0) FROM tab_removals r WHERE r.line_id = l.id)
        UNION ALL
        SELECT 'invoices that take off more than is on the first one, or that name nothing', count(*) FROM invoices i
            WHERE (i.kind = 'Original') <> (i.refers_to_id IS NULL) OR (i.kind = 'Adjustment') <> (i.return_id IS NOT NULL) OR (i.status = 'Issued') <> (i.number IS NOT NULL)
                OR (i.kind <> 'Adjustment' AND (SELECT coalesce(sum((l->>'net')::numeric + (l->>'tax')::numeric), 0) FROM jsonb_array_elements(i.content->'lines') l)
                    < (SELECT coalesce(sum((l->>'net')::numeric + (l->>'tax')::numeric), 0) FROM invoices a, jsonb_array_elements(a.content->'lines') l WHERE a.refers_to_id = i.id AND a.kind = 'Adjustment' AND a.status <> 'Dropped'))
        UNION ALL
        SELECT 'missing locks on records that stay', 19 - count(*) FROM pg_trigger
            WHERE tgname = 'no_delete' AND tgenabled = 'O' AND tgrelid::regclass::text IN (
                'orders', 'stock_reservations', 'refund_requests', 'shipments', 'order_contacts',
                'gateway_setups', 'gateway_payments', 'gateway_refunds', 'offline_tills', 'offline_sales', 'stock_transfers', 'delivery_steps', 'carrier_bookings', 'tabs', 'tab_lines', 'invoices', 'invoice_accounts', 'repairs', 'repair_steps')
        UNION ALL
        SELECT 'missing locks on finished records', 21 - count(*) FROM pg_trigger
            WHERE tgname IN ('append_only', 'only_before_issue', 'only_late_cost') AND tgenabled = 'O' AND tgrelid::regclass::text IN ('invoices',
                'stock_movements', 'payments', 'refunds', 'order_lines', 'returns', 'return_lines', 'audit_entries', 'configuration_versions',
                'delivery_settlements', 'delivery_settlement_payments', 'delivery_settlement_refunds', 'money_moves', 'supplier_returns', 'supplier_return_lines', 'customer_payments', 'product_imports', 'tab_rounds', 'tab_removals', 'repair_parts')
    ) checks WHERE wrong <> 0;
    IF problem IS NOT NULL THEN
        RAISE EXCEPTION 'The books are not correct: %', problem;
    END IF;
END $$;
