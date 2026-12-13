-- v3.2.7 L3 (own design, MIT): an integer-counting idiom of the corpus (cat8 76_ProgramCounter's add_bv, cat9 86_ClockManager's to_bv).
entity tobv is port (a, b : in bit_vector(7 downto 0); y : out bit_vector(7 downto 0)); end;
architecture rtl of tobv is
    function to_int(bv : bit_vector) return integer is
        variable result : integer := 0;
        variable power : integer := 1;
    begin
        for i in bv'low to bv'high loop
            if bv(i) = '1' then result := result + power; end if;
            power := power * 2;
        end loop;
        return result;
    end function;
    function to_bv(val : integer; width : integer) return bit_vector is
        variable result : bit_vector(width-1 downto 0);
        variable temp : integer := val;
    begin
        for i in 0 to width-1 loop
            if (temp mod 2) = 1 then result(i) := '1'; else result(i) := '0'; end if;
            temp := temp / 2;
        end loop;
        return result;
    end function;
begin
  y <= to_bv(to_int(a) + to_int(b), 8);
end;
