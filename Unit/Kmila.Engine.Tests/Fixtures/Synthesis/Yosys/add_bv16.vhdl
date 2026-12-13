-- v3.2.7 L3 (own design, MIT): an integer-counting idiom of the corpus (cat8 76_ProgramCounter's add_bv, cat9 86_ClockManager's to_bv).
entity addbv16 is port (a, b : in bit_vector(15 downto 0); y : out bit_vector(15 downto 0)); end;
architecture rtl of addbv16 is
    function add_bv(a, b : bit_vector) return bit_vector is
        variable result : bit_vector(a'range);
        variable carry : bit := '0';
        variable sum : integer;
    begin
        for i in a'low to a'high loop
            sum := 0;
            if a(i) = '1' then sum := sum + 1; end if;
            if b(i) = '1' then sum := sum + 1; end if;
            if carry = '1' then sum := sum + 1; end if;
            if sum >= 2 then carry := '1'; else carry := '0'; end if;
            if (sum mod 2) = 1 then result(i) := '1'; else result(i) := '0'; end if;
        end loop;
        return result;
    end function;
begin
  y <= add_bv(a, b);
end;
