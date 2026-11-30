-- A for-generate with its own signal (v3.2.4 I, G57): each copy has its own t.
entity genlocal_tb is
end entity;
architecture sim of genlocal_tb is
  signal a, y : bit_vector(3 downto 0) := "0000";
begin
  g : for i in 0 to 3 generate
    signal t : bit;
  begin
    t <= not a(i);
    y(i) <= t;
  end generate;
  process
  begin
    a <= "0101"; wait for 1 ns;
    a <= "1100"; wait for 1 ns;
    wait;
  end process;
end architecture;
