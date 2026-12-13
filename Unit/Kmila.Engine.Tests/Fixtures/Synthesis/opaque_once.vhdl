-- v3.2.7 L8 (own design, MIT; the pattern of 36_ElevatorSystem): a function whose loop bounds are read while running
-- (synthesis draws it opaque) is called at one site inside another function that the process calls twice. The
-- synthesis report says so once for that site, with its cause.
entity opaque_once is
  port (clk : in bit; pos : in integer range 0 to 7; req : in bit_vector(7 downto 0); a, b : out bit);
end entity;
architecture rtl of opaque_once is
  function any_above(p : integer; v : bit_vector) return bit is
  begin
    for i in p + 1 to 7 loop
      if v(i) = '1' then return '1'; end if;
    end loop;
    return '0';
  end function;
  function should_stop(p : integer; v : bit_vector) return bit is
  begin
    if v(p) = '1' and any_above(p, v) = '0' then return '1'; end if;
    return '0';
  end function;
begin
  process (clk) begin
    if clk'event and clk = '1' then
      a <= should_stop(pos, req);
      b <= should_stop(7 - pos, req);
    end if;
  end process;
end architecture;
